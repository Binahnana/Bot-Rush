using System.Collections;
using UnityEngine;

namespace Phosphor94
{
    public enum BossState
    {
        Warmup,
        Chasing,
        PoweringDown,
        Offline
    }

    public struct BossSpriteSet
    {
        public Sprite Torso0;
        public Sprite Torso1;
        public Sprite TorsoPowerDown;
        public Sprite TorsoDead;
        public Sprite SkullUpper;
        public Sprite SkullPowerDown;
        public Sprite SkullDead;
        public Sprite Jaw;
        public Sprite JawDead;
        public Sprite ArmUpper;
        public Sprite ArmFore;
        public Sprite Hand;
        public Sprite Glow;
    }

    public class MainframeChaseBoss : MonoBehaviour
    {
        private enum LaserPhase
        {
            Cooldown,
            Tracking,
            Locked,
            Firing
        }

        private const int CableCount = 4;
        private const int CableSegments = 7;
        private const float LaserRange = 28f;
        private const float LaserInitialCooldown = 2.8f;
        private const float LaserCooldownMin = 4.2f;
        private const float LaserCooldownMax = 5.2f;
        private const float LaserMinTriggerDx = 7.2f;
        private const float LaserTrackDuration = 0.70f;
        private const float LaserLockDuration = 0.85f;
        private const float LaserFireDuration = 0.32f;
        private const float LaserFireGraceDuration = 0.06f;

        // 2-Bone IK segment lengths matching native 16 PPU bone-steel sprites:
        // Upper sprite axle span = 48px = 3.00u -> scale 3.05/3.00 = 1.0167f
        // Fore sprite axle span  = 54px = 3.375u -> scale 3.45/3.375 = 1.0222f
        private const float ArmUpperLen = 3.05f;
        private const float ArmForeLen = 3.45f;
        private const float ArmUpperScale = ArmUpperLen / 3.00f;
        private const float ArmForeScale = ArmForeLen / 3.375f;
        private const float HandScale = 1.0f;
        private const float HandGroundOffsetY = 1.32f;
        private static readonly Color FarArmTint = new Color(0.66f, 0.64f, 0.58f, 1f);

        // Exact local anchor coordinates matching RetroAssetGenerator pixel layouts (16 PPU)
        private static readonly Vector3 TorsoReactorLocal = new Vector3(-0.25f, 2.50f, 0f);
        private static readonly Vector3 TorsoShoulderNearLocal = new Vector3(-1.375f, 1.125f, 0f);
        private static readonly Vector3 TorsoShoulderFarLocal = new Vector3(2.15f, 2.05f, 0f);
        private static readonly Vector3 HeadPivotLocal = new Vector3(3.05f, 2.18f, 0f);
        private static readonly Vector3 SkullEyeLeftLocal = new Vector3(-1.00f, 2.31f, 0f);
        private static readonly Vector3 SkullEyeRightLocal = new Vector3(1.31f, 2.31f, 0f);
        private static readonly Vector3 SkullBrainGlowLocal = new Vector3(0.75f, 3.69f, 0f);
        private static readonly Vector3 SkullMouthMuzzleLocal = new Vector3(0.45f, -0.25f, 0f);
        private static readonly Vector3 SkullJawHingeLocal = new Vector3(-1.375f, 0.125f, 0f);

        private struct ArmRig
        {
            public Transform UpperTr;
            public Transform ForeTr;
            public Transform HandTr;
            public SpriteRenderer UpperSr;
            public SpriteRenderer ForeSr;
            public SpriteRenderer HandSr;
            public bool WasPlanted;
            public float PlantGroundY;
            public float LastPhase;
        }

        public BossState State { get; private set; } = BossState.Warmup;

        private Vector3 _initialBossPos;
        private float _initialPlayerSpawnX;
        private Bounds _levelBounds;
        private Transform _player;
        private int _groundLayer;
        private int _hazardLayer;
        private SectorBuilder _sectorBuilder;
        private float _sanctuaryProtectX;

        private BossSpriteSet _sprites;

        private Transform _visualRoot;
        private SpriteRenderer _torsoSr;
        private SpriteRenderer _reactorGlowSr;

        private Transform _headPivot;
        private SpriteRenderer _skullSr;
        private SpriteRenderer _brainGlowSr;
        private SpriteRenderer _eyeGlowLeftSr;
        private SpriteRenderer _eyeGlowRightSr;
        private SpriteRenderer _mouthCannonGlowSr;
        private Transform _jawPivot;
        private SpriteRenderer _jawSr;

        private ArmRig _farArm;
        private ArmRig _nearArm;
        private BoxCollider2D _killCollider;

        private LineRenderer[] _cables;
        private Color[] _cableBaseColors;
        private Vector3[] _cableLocalAnchors;
        private float[] _cableLengths;
        private float[] _cablePhases;
        private float[] _cableAmps;
        private Material _lineMaterial;

        private LineRenderer _laserOuterLr;
        private LineRenderer _laserInnerLr;
        private SpriteRenderer _laserMuzzleSr;

        private float _stateTimer;
        private float _warmupDuration = 0.60f;
        private float _warmupRefPlayerX;
        private float _warmupRefPlayerY;
        private bool _warmupRefCaptured;
        private float _animTimer;
        private float _sparkTimer;
        private float _crushSfxCooldown;
        private float _residualSparkTimer = 1.2f;
        private float _currentSpeedX;
        private float _crawlPhase;
        private float _cableTime;
        private float _currentJawAngle = -3f;
        private float _targetJawAngle = -3f;
        private float _currentHeadTilt = 0f;
        private float _headLiftY;

        private LaserPhase _laserPhase = LaserPhase.Cooldown;
        private float _laserTimer;
        private Vector2 _laserAimDir = Vector2.right;
        private float _laserSparkTimer;

        private Vector3 _framingStartPos;
        private Vector3 _framingTargetPos;
        private float _floorY;

        private readonly Collider2D[] _crumbleHits = new Collider2D[32];
        private ContactFilter2D _groundFilter;

        public void Configure(
            Vector3 initialBossPos,
            float initialPlayerSpawnX,
            Bounds levelBounds,
            Transform playerTransform,
            int groundLayer,
            int hazardLayer,
            BossSpriteSet sprites,
            SectorBuilder sectorBuilder,
            float sanctuaryProtectX)
        {
            _initialBossPos = initialBossPos;
            _initialPlayerSpawnX = initialPlayerSpawnX;
            _levelBounds = levelBounds;
            _player = playerTransform;
            _groundLayer = groundLayer;
            _hazardLayer = hazardLayer;
            _sprites = sprites;
            _sectorBuilder = sectorBuilder;
            _sanctuaryProtectX = sanctuaryProtectX;

            gameObject.layer = _hazardLayer;

            _groundFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = 1 << _groundLayer,
                useTriggers = false
            };

            BuildHierarchy();

            float groundedY = SampleGroundHeight(_initialBossPos.x, _initialBossPos.y + 2.0f);
            transform.position = new Vector3(_initialBossPos.x, groundedY, 0f);
            _floorY = groundedY;

            float initPlayerY = _player != null ? _player.position.y : groundedY + 1.0f;
            EnterWarmup(0.60f, _initialPlayerSpawnX, initPlayerY);
        }

        private void OnDestroy()
        {
            if (_lineMaterial != null)
                Destroy(_lineMaterial);
        }

        private void BuildHierarchy()
        {
            if (_visualRoot != null) return;

            GameObject visualGo = new GameObject("VisualRoot");
            visualGo.transform.SetParent(transform, false);
            _visualRoot = visualGo.transform;

            // Far arm (behind skull & hunched torso, darkened for rich silhouette depth!)
            _farArm = CreateArmRig("FarArm", 12, FarArmTint);

            // Main hunched ribcage torso (bottom pivot sits flush on ground!)
            GameObject torsoGo = new GameObject("Torso");
            torsoGo.transform.SetParent(_visualRoot, false);
            torsoGo.transform.localPosition = Vector3.zero;
            _torsoSr = torsoGo.AddComponent<SpriteRenderer>();
            _torsoSr.sprite = _sprites.Torso0;
            _torsoSr.sortingOrder = 14;

            // Pulsing crimson reactor core glow deep behind armored rib cage
            GameObject reactorGo = new GameObject("ReactorGlow");
            reactorGo.transform.SetParent(_visualRoot, false);
            reactorGo.transform.localPosition = TorsoReactorLocal;
            reactorGo.transform.localScale = Vector3.one * 2.35f;
            _reactorGlowSr = reactorGo.AddComponent<SpriteRenderer>();
            _reactorGlowSr.sprite = _sprites.Glow;
            _reactorGlowSr.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, 0.42f);
            _reactorGlowSr.sortingOrder = 15;

            // Head pivot (giant diagonally cracked bone/mech skull + brain core + optic/socket eyes + jaw)
            GameObject headGo = new GameObject("HeadPivot");
            headGo.transform.SetParent(_visualRoot, false);
            headGo.transform.localPosition = HeadPivotLocal;
            _headPivot = headGo.transform;

            GameObject jawPivotGo = new GameObject("JawPivot");
            jawPivotGo.transform.SetParent(_headPivot, false);
            jawPivotGo.transform.localPosition = SkullJawHingeLocal;
            _jawPivot = jawPivotGo.transform;

            GameObject jawSrGo = new GameObject("JawSprite");
            jawSrGo.transform.SetParent(_jawPivot, false);
            jawSrGo.transform.localPosition = Vector3.zero;
            _jawSr = jawSrGo.AddComponent<SpriteRenderer>();
            _jawSr.sprite = _sprites.Jaw;
            _jawSr.sortingOrder = 16;

            GameObject skullGo = new GameObject("SkullUpper");
            skullGo.transform.SetParent(_headPivot, false);
            skullGo.transform.localPosition = Vector3.zero;
            _skullSr = skullGo.AddComponent<SpriteRenderer>();
            _skullSr.sprite = _sprites.SkullUpper;
            _skullSr.sortingOrder = 17;

            GameObject brainGlowGo = new GameObject("BrainCoreGlow");
            brainGlowGo.transform.SetParent(_headPivot, false);
            brainGlowGo.transform.localPosition = SkullBrainGlowLocal;
            brainGlowGo.transform.localScale = Vector3.one * 1.45f;
            _brainGlowSr = brainGlowGo.AddComponent<SpriteRenderer>();
            _brainGlowSr.sprite = _sprites.Glow;
            _brainGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, 0.40f);
            _brainGlowSr.sortingOrder = 18;

            GameObject mouthGlowGo = new GameObject("MouthCannonGlow");
            mouthGlowGo.transform.SetParent(_headPivot, false);
            mouthGlowGo.transform.localPosition = SkullMouthMuzzleLocal;
            mouthGlowGo.transform.localScale = Vector3.one * 0.90f;
            _mouthCannonGlowSr = mouthGlowGo.AddComponent<SpriteRenderer>();
            _mouthCannonGlowSr.sprite = _sprites.Glow;
            _mouthCannonGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, 0f);
            _mouthCannonGlowSr.enabled = false;
            _mouthCannonGlowSr.sortingOrder = 18;

            GameObject eyeLeftGo = new GameObject("EyeGlowLeft");
            eyeLeftGo.transform.SetParent(_headPivot, false);
            eyeLeftGo.transform.localPosition = SkullEyeLeftLocal;
            eyeLeftGo.transform.localScale = Vector3.one * 1.25f;
            _eyeGlowLeftSr = eyeLeftGo.AddComponent<SpriteRenderer>();
            _eyeGlowLeftSr.sprite = _sprites.Glow;
            _eyeGlowLeftSr.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, 0.60f);
            _eyeGlowLeftSr.sortingOrder = 19;

            GameObject eyeRightGo = new GameObject("EyeGlowRight");
            eyeRightGo.transform.SetParent(_headPivot, false);
            eyeRightGo.transform.localPosition = SkullEyeRightLocal;
            eyeRightGo.transform.localScale = Vector3.one * 1.32f;
            _eyeGlowRightSr = eyeRightGo.AddComponent<SpriteRenderer>();
            _eyeGlowRightSr.sprite = _sprites.Glow;
            _eyeGlowRightSr.color = RetroPalette.WithAlpha(RetroPalette.AmberBright, 0.62f);
            _eyeGlowRightSr.sortingOrder = 19;

            // Near arm (in front of torso & sweeping low below chin/face!)
            _nearArm = CreateArmRig("NearArm", 20, Color.white);

            // Shared Sprites/Default material for trailing tail cables & mouth laser beams
            Shader spriteShader = Shader.Find("Sprites/Default");
            _lineMaterial = new Material(spriteShader);

            BuildExposedCables();
            BuildLaserVisuals();

            // Fair ground-hugging kill collider matching giant hunched torso & skull silhouette
            _killCollider = gameObject.AddComponent<BoxCollider2D>();
            _killCollider.isTrigger = true;
            _killCollider.size = new Vector2(7.8f, 5.6f);
            _killCollider.offset = new Vector2(1.10f, 2.85f);
        }

        private ArmRig CreateArmRig(string namePrefix, int baseOrder, Color tint)
        {
            GameObject upperGo = new GameObject($"{namePrefix}Upper");
            upperGo.transform.SetParent(_visualRoot, false);
            upperGo.transform.localScale = Vector3.one * ArmUpperScale;
            SpriteRenderer upperSr = upperGo.AddComponent<SpriteRenderer>();
            upperSr.sprite = _sprites.ArmUpper;
            upperSr.color = tint;
            upperSr.sortingOrder = baseOrder;

            GameObject foreGo = new GameObject($"{namePrefix}Fore");
            foreGo.transform.SetParent(_visualRoot, false);
            foreGo.transform.localScale = Vector3.one * ArmForeScale;
            SpriteRenderer foreSr = foreGo.AddComponent<SpriteRenderer>();
            foreSr.sprite = _sprites.ArmFore;
            foreSr.color = tint;
            foreSr.sortingOrder = baseOrder + 1;

            GameObject handGo = new GameObject($"{namePrefix}Hand");
            handGo.transform.SetParent(_visualRoot, false);
            handGo.transform.localScale = Vector3.one * HandScale;
            SpriteRenderer handSr = handGo.AddComponent<SpriteRenderer>();
            handSr.sprite = _sprites.Hand;
            handSr.color = tint;
            handSr.sortingOrder = baseOrder + 1;

            return new ArmRig
            {
                UpperTr = upperGo.transform,
                ForeTr = foreGo.transform,
                HandTr = handGo.transform,
                UpperSr = upperSr,
                ForeSr = foreSr,
                HandSr = handSr,
                WasPlanted = true,
                PlantGroundY = 0f,
                LastPhase = 0f
            };
        }

        private void SetArmTint(ref ArmRig rig, Color tint)
        {
            if (rig.UpperSr != null) rig.UpperSr.color = tint;
            if (rig.ForeSr != null) rig.ForeSr.color = tint;
            if (rig.HandSr != null) rig.HandSr.color = tint;
        }

        private void SetEyeGlowState(bool enabled, Color color)
        {
            if (_eyeGlowLeftSr != null)
            {
                _eyeGlowLeftSr.enabled = enabled;
                _eyeGlowLeftSr.color = color;
            }
            if (_eyeGlowRightSr != null)
            {
                _eyeGlowRightSr.enabled = enabled;
                _eyeGlowRightSr.color = color;
            }
        }

        private void BuildExposedCables()
        {
            // 4 heavy severed trailing cables at lower-left tail end.
            _cables = new LineRenderer[CableCount];
            _cableLocalAnchors = new[]
            {
                new Vector3(-4.35f, 0.45f, 0f),
                new Vector3(-4.20f, 0.80f, 0f),
                new Vector3(-4.00f, 1.15f, 0f),
                new Vector3(-3.85f, 1.48f, 0f)
            };
            _cableBaseColors = new[]
            {
                new Color(0.56f, 0.14f, 0.11f, 1f), // Dark crimson conduit
                new Color(0.68f, 0.36f, 0.12f, 1f), // Copper wire
                new Color(0.26f, 0.24f, 0.20f, 1f), // Charcoal hydraulic hose
                new Color(0.66f, 0.44f, 0.14f, 1f)  // Dark amber cable
            };
            float[] widths = { 0.15f, 0.14f, 0.12f, 0.11f };
            _cableLengths = new[] { 3.20f, 3.75f, 4.20f, 4.60f };
            _cablePhases = new[] { 0.0f, 1.6f, 3.1f, 4.7f };
            _cableAmps = new[] { 0.22f, 0.26f, 0.24f, 0.28f };

            for (int i = 0; i < CableCount; i++)
            {
                GameObject go = new GameObject($"ExposedCable_{i}");
                go.transform.SetParent(transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = _lineMaterial;
                lr.sortingOrder = 11;
                lr.useWorldSpace = true;
                lr.positionCount = CableSegments;
                lr.numCapVertices = 2;
                lr.startWidth = widths[i];
                lr.endWidth = widths[i] * 0.60f;
                lr.startColor = _cableBaseColors[i];
                lr.endColor = Color.Lerp(_cableBaseColors[i], RetroPalette.ScreenBg, 0.32f);
                _cables[i] = lr;
            }
        }

        private void BuildLaserVisuals()
        {
            GameObject outerGo = new GameObject("BossLaserOuter");
            outerGo.transform.SetParent(transform, false);
            _laserOuterLr = outerGo.AddComponent<LineRenderer>();
            _laserOuterLr.sharedMaterial = _lineMaterial;
            _laserOuterLr.sortingOrder = 22;
            _laserOuterLr.useWorldSpace = true;
            _laserOuterLr.positionCount = 2;
            _laserOuterLr.numCapVertices = 2;
            _laserOuterLr.enabled = false;

            GameObject innerGo = new GameObject("BossLaserInner");
            innerGo.transform.SetParent(transform, false);
            _laserInnerLr = innerGo.AddComponent<LineRenderer>();
            _laserInnerLr.sharedMaterial = _lineMaterial;
            _laserInnerLr.sortingOrder = 23;
            _laserInnerLr.useWorldSpace = true;
            _laserInnerLr.positionCount = 2;
            _laserInnerLr.numCapVertices = 2;
            _laserInnerLr.enabled = false;

            GameObject muzzleGo = new GameObject("BossLaserMuzzleGlow");
            muzzleGo.transform.SetParent(_headPivot, false);
            muzzleGo.transform.localPosition = SkullMouthMuzzleLocal;
            muzzleGo.transform.localScale = Vector3.one * 0.9f;
            _laserMuzzleSr = muzzleGo.AddComponent<SpriteRenderer>();
            _laserMuzzleSr.sprite = _sprites.Glow;
            _laserMuzzleSr.sortingOrder = 24;
            _laserMuzzleSr.enabled = false;
        }

        private void DisableLaserImmediate()
        {
            _laserPhase = LaserPhase.Cooldown;
            _laserTimer = LaserInitialCooldown;
            _laserSparkTimer = 0f;
            if (_laserOuterLr != null) _laserOuterLr.enabled = false;
            if (_laserInnerLr != null) _laserInnerLr.enabled = false;
            if (_laserMuzzleSr != null) _laserMuzzleSr.enabled = false;
        }

        private Vector3 GetMouthMuzzleWorldPos()
        {
            if (_mouthCannonGlowSr != null)
                return _mouthCannonGlowSr.transform.position;
            if (_headPivot != null)
                return _headPivot.TransformPoint(SkullMouthMuzzleLocal);
            return transform.position + HeadPivotLocal + SkullMouthMuzzleLocal;
        }

        private bool TrySampleGroundHeight(float x, float searchFromY, out float groundY)
        {
            int groundMask = 1 << _groundLayer;
            RaycastHit2D[] hits = Physics2D.RaycastAll(
                new Vector2(x, searchFromY),
                Vector2.down,
                _levelBounds.size.y + 6.0f,
                groundMask);

            float maxAllowedY = Mathf.Max(6.2f, _levelBounds.max.y - 2.0f);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D h = hits[i];
                if (h.collider != null && !h.collider.isTrigger && h.normal.y > 0.5f && h.point.y < searchFromY - 0.05f)
                {
                    if (h.point.y > bestY)
                        bestY = h.point.y;
                }
            }

            if (bestY > float.MinValue)
            {
                groundY = Mathf.Clamp(bestY, _levelBounds.min.y + 0.5f, maxAllowedY);
                return true;
            }
            groundY = Mathf.Clamp(_levelBounds.min.y + 1.0f, 0.5f, maxAllowedY);
            return false;
        }

        private float SampleGroundHeight(float x, float searchFromY)
        {
            TrySampleGroundHeight(x, searchFromY, out float gY);
            return gY;
        }

        private bool FindSafeBossSpawnPos(float desiredX, float searchFromY, float refPlayerY, float maxAllowedX, out Vector3 safePos)
        {
            float minX = _levelBounds.min.x + 3.2f;
            float maxX = Mathf.Min(_levelBounds.max.x - 3.0f, maxAllowedX);
            int hazardMask = 1 << _hazardLayer;

            bool IsValid(float cx, out Vector3 result)
            {
                result = Vector3.zero;
                if (cx < minX || cx > maxX) return false;
                if (!TrySampleGroundHeight(cx, searchFromY, out float gY)) return false;
                if (gY < refPlayerY - 3.5f || gY <= _levelBounds.min.y + 1.1f) return false;
                Collider2D haz = Physics2D.OverlapBox(
                    new Vector2(cx, gY + 0.5f),
                    new Vector2(1.4f, 0.8f),
                    0f,
                    hazardMask);
                if (haz != null) return false;
                result = new Vector3(cx, gY, 0f);
                return true;
            }

            if (IsValid(desiredX, out safePos))
                return true;

            for (int step = 1; step <= 16; step++)
            {
                if (IsValid(desiredX - step * 0.5f, out safePos))
                    return true;
            }

            for (int step = 1; step <= 16; step++)
            {
                float cx = desiredX + step * 0.5f;
                if (cx > maxX) break;
                if (IsValid(cx, out safePos))
                    return true;
            }

            safePos = _initialBossPos;
            return false;
        }

        private void EnterWarmup(float duration, float refPlayerX, float refPlayerY)
        {
            State = BossState.Warmup;
            _stateTimer = 0f;
            _warmupDuration = duration;
            _warmupRefPlayerX = refPlayerX;
            _warmupRefPlayerY = refPlayerY;
            _warmupRefCaptured = false;
            _animTimer = 0f;
            _sparkTimer = 0.20f;
            _crushSfxCooldown = 0f;
            _currentSpeedX = 0f;
            _crawlPhase = 0.28f;
            _residualSparkTimer = 1.2f;
            _currentJawAngle = -3f;
            _targetJawAngle = -3f;
            _currentHeadTilt = 0f;
            _headLiftY = 0f;

            DisableLaserImmediate();

            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _visualRoot.localRotation = Quaternion.identity;
            }
            if (_headPivot != null)
            {
                _headPivot.localPosition = HeadPivotLocal;
                _headPivot.localRotation = Quaternion.Euler(0f, 0f, _currentHeadTilt);
            }
            if (_jawPivot != null)
            {
                _jawPivot.localRotation = Quaternion.Euler(0f, 0f, _currentJawAngle);
            }
            if (_torsoSr != null)
            {
                _torsoSr.sprite = _sprites.Torso0;
                _torsoSr.color = Color.white;
            }
            if (_skullSr != null)
            {
                _skullSr.sprite = _sprites.SkullUpper;
                _skullSr.color = Color.white;
            }
            if (_jawSr != null)
            {
                _jawSr.sprite = _sprites.Jaw;
                _jawSr.color = Color.white;
            }
            SetArmTint(ref _farArm, FarArmTint);
            SetArmTint(ref _nearArm, Color.white);

            if (_reactorGlowSr != null)
            {
                _reactorGlowSr.enabled = _sprites.Glow != null;
                _reactorGlowSr.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, 0.42f);
            }
            if (_brainGlowSr != null)
            {
                _brainGlowSr.enabled = _sprites.Glow != null;
                _brainGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, 0.40f);
            }
            SetEyeGlowState(_sprites.Glow != null, RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, 0.60f));
            if (_mouthCannonGlowSr != null)
            {
                _mouthCannonGlowSr.enabled = false;
                _mouthCannonGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, 0f);
            }

            SetCablesColorScale(1f);
            if (_killCollider != null)
                _killCollider.enabled = false;

            PoseIdleArms();
            UpdateCables(0f, overload: false, offline: false);
        }

        public void ResetForCheckpoint(Vector3 playerSpawnPos)
        {
            if (State == BossState.Offline || State == BossState.PoweringDown)
                return;

            DisableLaserImmediate();

            Vector3 spawnPos;
            if (Mathf.Abs(playerSpawnPos.x - _initialPlayerSpawnX) < 3.0f)
            {
                float gY = SampleGroundHeight(_initialBossPos.x, _initialBossPos.y + 2.0f);
                spawnPos = new Vector3(_initialBossPos.x, gY, 0f);
            }
            else
            {
                float desiredX = Mathf.Max(_levelBounds.min.x + 3.2f, playerSpawnPos.x - 12.0f);
                float maxAllowedX = playerSpawnPos.x - 8.5f;
                if (!FindSafeBossSpawnPos(desiredX, playerSpawnPos.y + 3.0f, playerSpawnPos.y, maxAllowedX, out spawnPos))
                {
                    float gY = SampleGroundHeight(_initialBossPos.x, _initialBossPos.y + 2.0f);
                    spawnPos = new Vector3(_initialBossPos.x, gY, 0f);
                }
            }

            transform.position = spawnPos;
            _floorY = spawnPos.y;
            EnterWarmup(0.55f, playerSpawnPos.x, playerSpawnPos.y);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                return;

            float dt = Time.deltaTime;

            if (State == BossState.Warmup)
            {
                UpdateWarmup(dt);
                UpdateCables(dt, overload: false, offline: false);
            }
            else if (State == BossState.Chasing)
            {
                UpdateChasing(dt);
                UpdateLaserAttack(dt);
                UpdateJawAndHead(dt);
                UpdateCables(dt, overload: false, offline: false);
            }
            else if (State == BossState.Offline)
            {
                UpdateOffline(Time.unscaledDeltaTime);
            }
        }

        private void UpdateWarmup(float dt)
        {
            _stateTimer += dt;
            _animTimer += dt;

            // Subtle breathing, slight jaw clench, dual eyes glowing while both bone arms reach forward on floor
            if (_visualRoot != null)
            {
                float breathY = Mathf.Sin(_stateTimer * 2.6f) * 0.06f;
                float tilt = Mathf.Sin(_stateTimer * 1.8f) * 1.1f;
                _visualRoot.localPosition = new Vector3(0f, breathY, 0f);
                _visualRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            _targetJawAngle = -2.5f + Mathf.Sin(_stateTimer * 2.8f) * 1.8f;
            _currentJawAngle = Mathf.Lerp(_currentJawAngle, _targetJawAngle, 1f - Mathf.Exp(-10f * dt));
            if (_jawPivot != null)
                _jawPivot.localRotation = Quaternion.Euler(0f, 0f, _currentJawAngle);

            if (_torsoSr != null)
                _torsoSr.sprite = (Mathf.FloorToInt(_animTimer * 4f) % 2 == 0) ? _sprites.Torso0 : (_sprites.Torso1 != null ? _sprites.Torso1 : _sprites.Torso0);

            if (_reactorGlowSr != null)
            {
                float rp = 0.30f + Mathf.Abs(Mathf.Sin(_stateTimer * 4.2f)) * 0.24f;
                _reactorGlowSr.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, rp);
            }
            if (_brainGlowSr != null)
            {
                float bp = 0.24f + Mathf.Abs(Mathf.Sin(_stateTimer * 5.6f)) * 0.22f;
                _brainGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, bp);
            }
            float ep = 0.46f + Mathf.Abs(Mathf.Sin(_stateTimer * 6.5f)) * 0.38f;
            SetEyeGlowState(_sprites.Glow != null, RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, ep));

            PoseIdleArms();

            if (_player != null && (!_warmupRefCaptured || _stateTimer < 0.20f))
            {
                _warmupRefPlayerX = _player.position.x;
                _warmupRefPlayerY = _player.position.y;
                _warmupRefCaptured = true;
                return;
            }

            bool playerMoved = _player != null &&
                (Mathf.Abs(_player.position.x - _warmupRefPlayerX) > 0.35f ||
                 Mathf.Abs(_player.position.y - _warmupRefPlayerY) > 0.45f);
            if (playerMoved)
            {
                StartChase();
            }
        }

        private float ComputeAudioDistanceGain(float fullDist, float fadeOutDist, float minFloor = 0f)
        {
            if (_player == null) return 1f;
            float dist = Mathf.Abs(_player.position.x - transform.position.x);
            float t = Mathf.InverseLerp(fadeOutDist, fullDist, dist);
            return Mathf.Lerp(minFloor, 1f, t * t * (3f - 2f * t));
        }

        private void StartChase()
        {
            State = BossState.Chasing;
            _stateTimer = 0f;
            _sparkTimer = 0.08f;
            _laserPhase = LaserPhase.Cooldown;
            _laserTimer = LaserInitialCooldown;
            if (_killCollider != null)
                _killCollider.enabled = true;
            if (_visualRoot != null)
                _visualRoot.localPosition = Vector3.zero;
            RetroAudioManager.Instance?.PlayBossAlarm();
            RetroCameraRig.Instance?.Shake(0.18f, 0.26f);
        }

        private void UpdateChasing(float dt)
        {
            _stateTimer += dt;
            _animTimer += dt;
            if (_crushSfxCooldown > 0f) _crushSfxCooldown -= dt;

            float baseTargetSpeed = 5.35f;
            float dx = 7.0f;
            if (_player != null)
            {
                dx = _player.position.x - transform.position.x;
                if (dx > 9.5f)
                    baseTargetSpeed = 9.2f;
                else if (dx > 6.8f)
                    baseTargetSpeed = Mathf.Lerp(5.5f, 7.9f, (dx - 6.8f) / 2.7f);
                else if (dx >= 4.6f)
                    baseTargetSpeed = 5.5f;
                else if (dx > 0f)
                    baseTargetSpeed = 4.85f;
                else
                    baseTargetSpeed = 3.2f;
            }

            // Heavy dragging surge tied directly to alternating hand pull phases!
            float pNear = Mathf.Repeat(_crawlPhase + 0.5f, 1f);
            float pFar = Mathf.Repeat(_crawlPhase, 1f);
            bool dragging = (pNear >= 0.42f && pNear <= 0.78f) || (pFar >= 0.42f && pFar <= 0.78f);
            float gaitMul = dragging ? 1.22f : 0.82f;
            float targetSpeedX = baseTargetSpeed * gaitMul;
            bool bracingForLaser = (_laserPhase == LaserPhase.Locked || _laserPhase == LaserPhase.Firing);
            if (bracingForLaser)
                targetSpeedX *= 0.50f;

            float maxBossX = Mathf.Min(_levelBounds.max.x - 3.0f, _sanctuaryProtectX + 3.0f);
            bool parkedAtSanctuary = transform.position.x >= maxBossX - 0.01f && _player != null && _player.position.x >= _sanctuaryProtectX;

            Vector3 pos = transform.position;
            float prevX = pos.x;
            if (parkedAtSanctuary)
            {
                _currentSpeedX = 0f;
                pos.x = maxBossX;
            }
            else
            {
                _currentSpeedX = Mathf.MoveTowards(_currentSpeedX, targetSpeedX, 18f * dt);
                pos.x = Mathf.Min(pos.x + _currentSpeedX * dt, maxBossX);
            }
            float movedX = Mathf.Max(0f, pos.x - prevX);

            // Ground hugging terrain follower: sample under hunched ribcage & under forward hand landing zone!
            float maxAllowedY = Mathf.Max(6.2f, _levelBounds.max.y - 2.0f);
            float chestGround = SampleGroundHeight(pos.x + 0.8f, pos.y + 4.5f);
            float frontGround = SampleGroundHeight(pos.x + 5.8f, pos.y + 5.0f);
            float desiredGroundY = Mathf.Clamp(Mathf.Max(chestGround, frontGround), 0.5f, maxAllowedY);
            pos.y = Mathf.MoveTowards(pos.y, desiredGroundY, (bracingForLaser ? 1.8f : 7.5f) * dt);
            transform.position = pos;
            _floorY = pos.y;

            // Advance crawl cycle strictly by real horizontal distance crawled
            _crawlPhase += movedX / 5.4f;

            // Heavy torso heave & slight lunge pitch synced to pulling hands
            if (_visualRoot != null)
            {
                float heaveY = parkedAtSanctuary
                    ? Mathf.Sin(_stateTimer * 2.8f) * 0.07f
                    : Mathf.Abs(Mathf.Sin(_crawlPhase * Mathf.PI * 2f)) * 0.20f;
                float pitch = parkedAtSanctuary
                    ? Mathf.Sin(_stateTimer * 1.9f) * 1.1f
                    : Mathf.Sin(_crawlPhase * Mathf.PI * 2f) * 2.8f;
                _visualRoot.localPosition = new Vector3(0f, heaveY, 0f);
                _visualRoot.localRotation = Quaternion.Euler(0f, 0f, pitch);
            }

            if (_torsoSr != null)
                _torsoSr.sprite = (Mathf.FloorToInt(_animTimer * 8f) % 2 == 0) ? _sprites.Torso0 : (_sprites.Torso1 != null ? _sprites.Torso1 : _sprites.Torso0);

            if (_reactorGlowSr != null)
            {
                float rp = 0.34f + Mathf.Sin(_stateTimer * 9f) * 0.16f;
                _reactorGlowSr.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, rp);
            }
            if (_brainGlowSr != null)
            {
                float bp = 0.28f + Mathf.Sin(_stateTimer * 12f) * 0.18f;
                Color bCol = (_laserPhase == LaserPhase.Locked || _laserPhase == LaserPhase.Firing)
                    ? RetroPalette.AmberBright
                    : RetroPalette.CrimsonHazard;
                _brainGlowSr.color = RetroPalette.WithAlpha(bCol, bp);
            }

            // Update both giant 2-Bone IK bone-steel arms!
            if (parkedAtSanctuary)
                PoseIdleArms();
            else
                UpdateCrawlGaitAndArms(pos.y, playImpacts: dx < 18f);

            // Trailing tail cable sparks
            _sparkTimer -= dt;
            if (_sparkTimer <= 0f)
            {
                _sparkTimer = 0.16f;
                if (_cables != null)
                {
                    int ci = Random.Range(0, CableCount);
                    Vector3 tailTip = _cables[ci].GetPosition(CableSegments - 1);
                    RetroVfxManager.Instance?.PlayBossChaseSpark(tailTip);
                }
                if (Random.value < 0.45f)
                {
                    RetroVfxManager.Instance?.PlayBossChaseSpark(transform.position + new Vector3(-4.0f, Random.Range(0.35f, 1.55f), 0f));
                }
            }

            // Terrain crushing:
            // 1) Forward upper obstacle crusher (preserves current floor supporting the crawling hands!)
            float safeProtectX = _player != null
                ? Mathf.Min(_sanctuaryProtectX, _player.position.x - 1.8f)
                : _sanctuaryProtectX;

            if (_sectorBuilder != null)
            {
                Bounds upperCrush = new Bounds();
                upperCrush.SetMinMax(
                    new Vector3(pos.x - 3.2f, pos.y + 0.55f, -2f),
                    new Vector3(pos.x + 6.4f, pos.y + 8.6f, 2f));
                int c1 = _sectorBuilder.CrushTerrainInRect(upperCrush, safeProtectX);

                // 2) Rear floor shredder behind the severed spine (hands stay on solid ground while rear floor collapses!)
                Bounds rearFloorCrush = new Bounds();
                rearFloorCrush.SetMinMax(
                    new Vector3(pos.x - 5.2f, pos.y - 1.8f, -2f),
                    new Vector3(pos.x - 0.8f, pos.y + 1.0f, 2f));
                int c2 = _sectorBuilder.CrushTerrainInRect(rearFloorCrush, safeProtectX);

                if ((c1 + c2) > 0 && _crushSfxCooldown <= 0f)
                {
                    _crushSfxCooldown = 0.28f;
                    float crushGain = ComputeAudioDistanceGain(7f, 20f, 0f);
                    if (crushGain > 0.05f)
                        RetroAudioManager.Instance?.PlayTerrainCrush(crushGain);
                    RetroCameraRig.Instance?.Shake(0.09f, 0.10f);
                }
            }

            // Pre-trigger crumble platforms along the boss's forward crawl path (respecting safeProtectX!)
            int hits = Physics2D.OverlapBox(
                new Vector2(pos.x + 4.2f, pos.y + 1.6f),
                new Vector2(4.2f, 5.2f),
                0f,
                _groundFilter,
                _crumbleHits);
            for (int i = 0; i < hits; i++)
            {
                Collider2D col = _crumbleHits[i];
                if (col == null) continue;
                if (col.bounds.max.x >= safeProtectX) continue;
                CrumblePlatform cp = col.GetComponent<CrumblePlatform>();
                if (cp != null)
                {
                    cp.TriggerCrumble(0.16f, silent: true);
                }
            }
        }

        private void PoseIdleArms()
        {
            if (_visualRoot == null) return;
            Vector3 farShoulder = _visualRoot.TransformPoint(TorsoShoulderFarLocal);
            Vector3 nearShoulder = _visualRoot.TransformPoint(TorsoShoulderNearLocal);

            float farTargetX = transform.position.x + 5.85f;
            float nearTargetX = transform.position.x + 4.75f;
            float farGround = SampleGroundHeight(farTargetX, transform.position.y + 4.5f);
            float nearGround = SampleGroundHeight(nearTargetX, transform.position.y + 4.5f);

            Vector3 farHand = new Vector3(farTargetX, farGround + HandGroundOffsetY, 0f);
            Vector3 nearHand = new Vector3(nearTargetX, nearGround + HandGroundOffsetY, 0f);

            SolveTwoBoneIK(ref _farArm, farShoulder, farHand, 0f);
            SolveTwoBoneIK(ref _nearArm, nearShoulder, nearHand, 2f);
        }

        private void UpdateCrawlGaitAndArms(float bossY, bool playImpacts)
        {
            if (_visualRoot == null) return;

            float pFar = Mathf.Repeat(_crawlPhase, 1f);
            float pNear = Mathf.Repeat(_crawlPhase + 0.5f, 1f);

            UpdateSingleCrawlArm(ref _farArm, pFar, bossY, playImpacts, isNearArm: false);
            UpdateSingleCrawlArm(ref _nearArm, pNear, bossY, playImpacts, isNearArm: true);
        }

        private void UpdateSingleCrawlArm(ref ArmRig arm, float phase, float bossY, bool playImpacts, bool isNearArm)
        {
            // Shoulder protraction/retraction keeps low sweeping near arm completely clear of skull face & teeth!
            float shoulderProtract;
            if (phase < 0.42f)
            {
                float u = phase / 0.42f;
                shoulderProtract = isNearArm
                    ? Mathf.Lerp(-0.50f, 0.35f, u)
                    : Mathf.Lerp(-0.25f, 0.30f, u);
            }
            else
            {
                float u = (phase - 0.42f) / 0.58f;
                shoulderProtract = isNearArm
                    ? Mathf.Lerp(0.35f, -0.50f, u)
                    : Mathf.Lerp(0.30f, -0.25f, u);
            }

            Vector3 baseShoulder = isNearArm ? TorsoShoulderNearLocal : TorsoShoulderFarLocal;
            Vector3 shoulderWorld = _visualRoot.TransformPoint(baseShoulder + new Vector3(shoulderProtract, 0f, 0f));

            float bossX = transform.position.x;
            float backX = isNearArm ? (bossX + 3.65f) : (bossX + 4.85f);
            float reachX = isNearArm ? (bossX + 5.25f) : (bossX + 6.95f);

            Vector3 handWorld;
            float handRotDeg;

            if (phase < 0.42f)
            {
                // Swing phase: near arm sweeps low beneath jaw/face; far arm arcs ahead of skull!
                float u = phase / 0.42f;
                float hx = Mathf.Lerp(backX, reachX, u);
                float groundAtReach = SampleGroundHeight(reachX, bossY + 5.0f);
                float startGround = SampleGroundHeight(backX, bossY + 4.5f);
                float baseY = Mathf.Lerp(startGround, groundAtReach, u) + HandGroundOffsetY;
                float arcHeight = isNearArm ? 0.50f : 1.35f;
                float arcY = Mathf.Sin(u * Mathf.PI) * arcHeight;
                handWorld = new Vector3(hx, baseY + arcY, 0f);
                handRotDeg = Mathf.Lerp(6f, isNearArm ? -14f : -24f, Mathf.Sin(u * Mathf.PI * 0.85f));
                arm.WasPlanted = false;
                arm.PlantGroundY = groundAtReach;
            }
            else
            {
                // Stance / Drag phase: 4 steel-tipped claws dig into floor & pull giant body forward!
                bool justSlammed = !arm.WasPlanted || (arm.LastPhase < 0.42f && phase >= 0.42f);
                float u = (phase - 0.42f) / 0.58f;
                float hx = Mathf.Lerp(reachX, backX, u);
                float groundY = SampleGroundHeight(hx, bossY + 4.5f);
                arm.PlantGroundY = groundY;
                handWorld = new Vector3(hx, groundY + HandGroundOffsetY, 0f);
                handRotDeg = Mathf.Lerp(-2f, 5f, u);

                if (justSlammed)
                {
                    arm.WasPlanted = true;
                    if (playImpacts)
                    {
                        float stepGain = ComputeAudioDistanceGain(6f, 18f, 0f);
                        if (stepGain > 0.05f)
                            RetroAudioManager.Instance?.PlayBossStep(stepGain);
                        RetroVfxManager.Instance?.PlayBossChaseSpark(new Vector3(hx + 0.55f, groundY + 0.10f, 0f));
                        RetroCameraRig.Instance?.Shake(0.14f, 0.13f);
                    }
                }
            }

            arm.LastPhase = phase;
            SolveTwoBoneIK(ref arm, shoulderWorld, handWorld, handRotDeg);
        }

        private void SolveTwoBoneIK(ref ArmRig arm, Vector3 shoulderPos, Vector3 handPos, float handRotDeg)
        {
            Vector2 delta = new Vector2(handPos.x - shoulderPos.x, handPos.y - shoulderPos.y);
            float maxReach = ArmUpperLen + ArmForeLen - 0.06f;
            float dist = Mathf.Clamp(delta.magnitude, 0.35f, maxReach);
            float baseAngle = Mathf.Atan2(delta.y, delta.x);

            // Law of cosines -> elbow ALWAYS bends UPWARD (+Y) like an imposing skeletal crawler!
            float cosShoulder = Mathf.Clamp(
                (ArmUpperLen * ArmUpperLen + dist * dist - ArmForeLen * ArmForeLen) / (2f * ArmUpperLen * dist),
                -1f,
                1f);
            float shoulderOffset = Mathf.Acos(cosShoulder);
            float upperAngle = baseAngle + shoulderOffset;

            Vector3 elbowPos = shoulderPos + new Vector3(
                Mathf.Cos(upperAngle) * ArmUpperLen,
                Mathf.Sin(upperAngle) * ArmUpperLen,
                0f);

            // Guard: ensure elbow prefers +Y arching above the ground when reaching straight horizontally
            if (elbowPos.y < Mathf.Max(shoulderPos.y, handPos.y) - 0.6f)
            {
                float altAngle = baseAngle - shoulderOffset;
                Vector3 altElbow = shoulderPos + new Vector3(
                    Mathf.Cos(altAngle) * ArmUpperLen,
                    Mathf.Sin(altAngle) * ArmUpperLen,
                    0f);
                if (altElbow.y > elbowPos.y)
                {
                    upperAngle = altAngle;
                    elbowPos = altElbow;
                }
            }

            float foreAngle = Mathf.Atan2(handPos.y - elbowPos.y, handPos.x - elbowPos.x);

            if (arm.UpperTr != null)
            {
                arm.UpperTr.position = shoulderPos;
                arm.UpperTr.rotation = Quaternion.Euler(0f, 0f, upperAngle * Mathf.Rad2Deg);
            }
            if (arm.ForeTr != null)
            {
                arm.ForeTr.position = elbowPos;
                arm.ForeTr.rotation = Quaternion.Euler(0f, 0f, foreAngle * Mathf.Rad2Deg);
            }
            if (arm.HandTr != null)
            {
                arm.HandTr.position = handPos;
                arm.HandTr.rotation = Quaternion.Euler(0f, 0f, handRotDeg);
            }
        }

        private void UpdateJawAndHead(float dt)
        {
            float targetLiftY = 0f;
            if (_laserPhase == LaserPhase.Tracking)
            {
                targetLiftY = 0.32f;
                _targetJawAngle = -23f;
                _currentHeadTilt = Mathf.Lerp(_currentHeadTilt, 8f, 1f - Mathf.Exp(-8f * dt));
            }
            else if (_laserPhase == LaserPhase.Locked)
            {
                targetLiftY = 0.36f;
                _targetJawAngle = -25f;
                _currentHeadTilt = Mathf.Lerp(_currentHeadTilt, 9.5f, 1f - Mathf.Exp(-10f * dt));
            }
            else if (_laserPhase == LaserPhase.Firing)
            {
                targetLiftY = 0.40f;
                _targetJawAngle = -27f + Mathf.Sin(_stateTimer * 60f) * 1.5f;
                float recoil = Mathf.Sin(_stateTimer * 52f) * 2.0f;
                _currentHeadTilt = 10f + recoil;
            }
            else
            {
                // Keep skull low-slung with crisp compact vertical teeth during normal crawl
                _targetJawAngle = -4f + Mathf.Sin(_crawlPhase * Mathf.PI * 2f) * 2.0f;
                float lookTilt = 0f;
                if (_player != null)
                {
                    float dy = _player.position.y - (transform.position.y + HeadPivotLocal.y + 1.0f);
                    lookTilt = Mathf.Clamp(dy * 1.5f, -4f, 6f);
                }
                _currentHeadTilt = Mathf.Lerp(_currentHeadTilt, lookTilt, 1f - Mathf.Exp(-5f * dt));
            }

            _headLiftY = Mathf.Lerp(_headLiftY, targetLiftY, 1f - Mathf.Exp(-10f * dt));
            _currentJawAngle = Mathf.Lerp(_currentJawAngle, _targetJawAngle, 1f - Mathf.Exp(-12f * dt));

            if (_headPivot != null)
            {
                Vector3 headRecoil = _laserPhase == LaserPhase.Firing
                    ? new Vector3(Random.Range(-0.08f, -0.02f), 0f, 0f)
                    : Vector3.zero;
                _headPivot.localPosition = HeadPivotLocal + new Vector3(0f, _headLiftY, 0f) + headRecoil;
                _headPivot.localRotation = Quaternion.Euler(0f, 0f, _currentHeadTilt);
            }
            if (_jawPivot != null)
            {
                _jawPivot.localRotation = Quaternion.Euler(0f, 0f, _currentJawAngle);
            }

            float pulse = _laserPhase == LaserPhase.Firing ? 0.92f : (0.48f + Mathf.Sin(_stateTimer * 9f) * 0.18f);
            Color eyeCol = RetroPalette.WithAlpha(
                _laserPhase == LaserPhase.Locked ? RetroPalette.AmberBright : RetroPalette.CrimsonHazard,
                pulse);
            SetEyeGlowState(_sprites.Glow != null, eyeCol);

            if (_mouthCannonGlowSr != null)
            {
                bool activeMouthGlow = _laserPhase != LaserPhase.Cooldown && _sprites.Glow != null;
                _mouthCannonGlowSr.enabled = activeMouthGlow;
                if (activeMouthGlow)
                {
                    float mAlpha = _laserPhase switch
                    {
                        LaserPhase.Tracking => 0.62f,
                        LaserPhase.Locked => 0.90f,
                        LaserPhase.Firing => 1.0f,
                        _ => 0f
                    };
                    Color mCol = (_laserPhase == LaserPhase.Locked || _laserPhase == LaserPhase.Firing)
                        ? RetroPalette.AmberBright
                        : RetroPalette.AmberAccent;
                    _mouthCannonGlowSr.color = RetroPalette.WithAlpha(mCol, mAlpha);
                    float mScale = _laserPhase switch
                    {
                        LaserPhase.Tracking => 1.15f,
                        LaserPhase.Locked => 1.65f,
                        LaserPhase.Firing => 2.10f,
                        _ => 0.65f
                    };
                    _mouthCannonGlowSr.transform.localScale = Vector3.one * mScale;
                }
            }
        }

        private Vector3 GetPlayerAimPoint()
        {
            if (_player == null) return transform.position + Vector3.right * 8f;
            BoxCollider2D pCol = _player.GetComponent<BoxCollider2D>();
            return pCol != null ? pCol.bounds.center : _player.position + Vector3.up * 0.4f;
        }

        private Vector3 ComputeLaserEndpoint(Vector3 start, Vector2 dir, out float hitDist)
        {
            hitDist = LaserRange;
            int groundMask = 1 << _groundLayer;
            RaycastHit2D[] hits = Physics2D.RaycastAll(start, dir, LaserRange, groundMask);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D h = hits[i];
                if (h.collider == null || h.collider.isTrigger || h.collider.usedByEffector) continue;
                if (h.distance >= 0.1f && h.distance < hitDist)
                    hitDist = h.distance;
            }
            return start + new Vector3(dir.x, dir.y, 0f) * hitDist;
        }

        private static Vector2 ComputeClampedAimDir(Vector3 muzzlePos, Vector3 targetPos)
        {
            Vector2 toTarget = new Vector2(
                Mathf.Max(1.5f, targetPos.x - muzzlePos.x),
                targetPos.y - muzzlePos.y);
            Vector2 dir = toTarget.normalized;
            dir.y = Mathf.Clamp(dir.y, -0.44f, 0.38f);
            dir.x = Mathf.Sqrt(Mathf.Max(0.1f, 1f - dir.y * dir.y));
            return dir;
        }

        private void UpdateLaserAttack(float dt)
        {
            if (State != BossState.Chasing || _player == null)
            {
                DisableLaserImmediate();
                return;
            }

            float dx = _player.position.x - transform.position.x;
            if (dx < LaserMinTriggerDx || _player.position.x >= _sanctuaryProtectX - 1.5f)
            {
                if (_laserPhase != LaserPhase.Cooldown)
                    DisableLaserImmediate();
                else
                    _laserTimer = Mathf.Max(_laserTimer, 0.6f);
                return;
            }

            Vector3 muzzlePos = GetMouthMuzzleWorldPos();

            switch (_laserPhase)
            {
                case LaserPhase.Cooldown:
                {
                    _laserTimer -= dt;
                    if (_laserOuterLr != null) _laserOuterLr.enabled = false;
                    if (_laserInnerLr != null) _laserInnerLr.enabled = false;
                    if (_laserMuzzleSr != null) _laserMuzzleSr.enabled = false;
                    if (_laserTimer <= 0f)
                    {
                        _laserPhase = LaserPhase.Tracking;
                        _laserTimer = LaserTrackDuration;
                        _laserAimDir = ComputeClampedAimDir(muzzlePos, GetPlayerAimPoint());
                    }
                    break;
                }
                case LaserPhase.Tracking:
                {
                    _laserTimer -= dt;
                    Vector2 targetDir = ComputeClampedAimDir(muzzlePos, GetPlayerAimPoint());
                    _laserAimDir = Vector2.Lerp(_laserAimDir, targetDir, 1f - Mathf.Exp(-4.5f * dt)).normalized;

                    Vector3 start = muzzlePos;
                    Vector3 end = ComputeLaserEndpoint(start, _laserAimDir, out _);
                    float blink = (Mathf.FloorToInt(_laserTimer * 20f) % 2 == 0) ? 0.85f : 0.40f;

                    if (_laserOuterLr != null)
                    {
                        _laserOuterLr.enabled = true;
                        _laserOuterLr.startWidth = 0.10f;
                        _laserOuterLr.endWidth = 0.10f;
                        Color c = RetroPalette.WithAlpha(RetroPalette.AmberAccent, blink);
                        _laserOuterLr.startColor = c;
                        _laserOuterLr.endColor = RetroPalette.WithAlpha(RetroPalette.AmberAccent, blink * 0.55f);
                        _laserOuterLr.SetPosition(0, start);
                        _laserOuterLr.SetPosition(1, end);
                    }
                    if (_laserInnerLr != null) _laserInnerLr.enabled = false;
                    if (_laserMuzzleSr != null)
                    {
                        _laserMuzzleSr.enabled = _sprites.Glow != null;
                        _laserMuzzleSr.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, 0.62f);
                        _laserMuzzleSr.transform.localScale = Vector3.one * 1.25f;
                    }

                    if (_laserTimer <= 0f)
                    {
                        _laserPhase = LaserPhase.Locked;
                        _laserTimer = LaserLockDuration;
                        RetroAudioManager.Instance?.PlayLaserCharge(ComputeAudioDistanceGain(10f, 26f, 0.55f));
                        RetroVfxManager.Instance?.PlayBossLaserMuzzle(muzzlePos);
                    }
                    break;
                }
                case LaserPhase.Locked:
                {
                    _laserTimer -= dt;
                    float lockProgress = 1f - Mathf.Clamp01(_laserTimer / LaserLockDuration);
                    Vector3 start = muzzlePos;
                    Vector3 end = ComputeLaserEndpoint(start, _laserAimDir, out _);
                    bool hi = (Mathf.FloorToInt(_laserTimer * 24f) % 2 == 0);

                    if (_laserOuterLr != null)
                    {
                        _laserOuterLr.enabled = true;
                        float corridorW = Mathf.Lerp(0.55f, 0.95f, lockProgress);
                        _laserOuterLr.startWidth = corridorW;
                        _laserOuterLr.endWidth = corridorW;
                        Color c = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, hi ? 0.24f : 0.14f);
                        _laserOuterLr.startColor = c;
                        _laserOuterLr.endColor = c;
                        _laserOuterLr.SetPosition(0, start);
                        _laserOuterLr.SetPosition(1, end);
                    }
                    if (_laserInnerLr != null)
                    {
                        _laserInnerLr.enabled = true;
                        float centerW = Mathf.Lerp(0.10f, 0.22f, lockProgress);
                        _laserInnerLr.startWidth = centerW;
                        _laserInnerLr.endWidth = centerW;
                        Color c = hi ? RetroPalette.AmberBright : RetroPalette.CrimsonHazard;
                        _laserInnerLr.startColor = c;
                        _laserInnerLr.endColor = RetroPalette.WithAlpha(c, 0.85f);
                        _laserInnerLr.SetPosition(0, start);
                        _laserInnerLr.SetPosition(1, end);
                    }
                    if (_laserMuzzleSr != null)
                    {
                        _laserMuzzleSr.enabled = _sprites.Glow != null;
                        float scale = Mathf.Lerp(1.6f, 2.9f, lockProgress);
                        _laserMuzzleSr.color = hi ? RetroPalette.AmberBright : RetroPalette.CrimsonHazard;
                        _laserMuzzleSr.transform.localScale = Vector3.one * scale;
                    }

                    if (_laserTimer <= 0f)
                    {
                        _laserPhase = LaserPhase.Firing;
                        _laserTimer = LaserFireDuration;
                        _laserSparkTimer = 0.04f;
                        RetroAudioManager.Instance?.PlayBossLaserFire(ComputeAudioDistanceGain(10f, 26f, 0.55f));
                        RetroCameraRig.Instance?.Shake(0.24f, 0.30f);
                        RetroVfxManager.Instance?.PlayBossLaserMuzzle(muzzlePos);
                    }
                    break;
                }
                case LaserPhase.Firing:
                {
                    _laserTimer -= dt;
                    Vector3 start = muzzlePos;
                    Vector3 end = ComputeLaserEndpoint(start, _laserAimDir, out float hitDist);
                    float pulse = Mathf.Sin(_laserTimer * 52f) * 0.10f;

                    if (_laserOuterLr != null)
                    {
                        _laserOuterLr.enabled = true;
                        _laserOuterLr.startWidth = 1.08f + pulse;
                        _laserOuterLr.endWidth = 1.08f + pulse * 0.8f;
                        _laserOuterLr.startColor = RetroPalette.CrimsonHazard;
                        _laserOuterLr.endColor = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, 0.88f);
                        _laserOuterLr.SetPosition(0, start);
                        _laserOuterLr.SetPosition(1, end);
                    }
                    if (_laserInnerLr != null)
                    {
                        _laserInnerLr.enabled = true;
                        _laserInnerLr.startWidth = 0.40f + pulse * 0.4f;
                        _laserInnerLr.endWidth = 0.40f + pulse * 0.4f;
                        _laserInnerLr.startColor = RetroPalette.AmberBright;
                        _laserInnerLr.endColor = RetroPalette.AmberBright;
                        _laserInnerLr.SetPosition(0, start);
                        _laserInnerLr.SetPosition(1, end);
                    }
                    if (_laserMuzzleSr != null)
                    {
                        _laserMuzzleSr.enabled = _sprites.Glow != null;
                        _laserMuzzleSr.color = RetroPalette.AmberBright;
                        _laserMuzzleSr.transform.localScale = Vector3.one * (3.8f + pulse * 2.2f);
                    }

                    _laserSparkTimer -= dt;
                    if (_laserSparkTimer <= 0f)
                    {
                        _laserSparkTimer = 0.06f;
                        float dist = hitDist > 2.0f ? Random.Range(2.0f, Mathf.Min(18.0f, hitDist)) : hitDist;
                        Vector3 sparkPos = start + new Vector3(_laserAimDir.x, _laserAimDir.y, 0f) * dist;
                        RetroVfxManager.Instance?.PlayBossLaserBeamSparks(sparkPos);
                    }

                    // Fair inner-core hitbox aligned strictly to the truncated bright core, after ignition grace frames
                    if (_laserTimer <= (LaserFireDuration - LaserFireGraceDuration))
                    {
                        BoxCollider2D pCol = _player.GetComponent<BoxCollider2D>();
                        if (pCol != null)
                        {
                            Bounds pb = pCol.bounds;
                            bool overlapX = (pb.center.x + 0.22f) >= start.x && (pb.center.x - 0.22f) <= end.x;
                            if (overlapX)
                            {
                                float rayDx = Mathf.Clamp(pb.center.x - start.x, 0f, Mathf.Max(0f, end.x - start.x));
                                float beamYAtPlayer = start.y + rayDx * (_laserAimDir.y / Mathf.Max(0.25f, _laserAimDir.x));
                                float playerHalfH = Mathf.Min(pb.extents.y, 0.26f);
                                bool overlapY = Mathf.Abs(pb.center.y - beamYAtPlayer) <= (playerHalfH + 0.18f);
                                if (overlapY)
                                {
                                    GameManager.Instance?.OnPlayerDeath();
                                }
                            }
                        }
                    }

                    if (_laserTimer <= 0f)
                    {
                        _laserPhase = LaserPhase.Cooldown;
                        _laserTimer = Random.Range(LaserCooldownMin, LaserCooldownMax);
                        if (_laserOuterLr != null) _laserOuterLr.enabled = false;
                        if (_laserInnerLr != null) _laserInnerLr.enabled = false;
                        if (_laserMuzzleSr != null) _laserMuzzleSr.enabled = false;
                    }
                    break;
                }
            }
        }

        private void UpdateCables(float dt, bool overload, bool offline)
        {
            if (_cables == null) return;
            _cableTime += dt * (overload ? 4.8f : 1.0f);

            for (int i = 0; i < _cables.Length; i++)
            {
                LineRenderer lr = _cables[i];
                if (lr == null) continue;

                Transform anchorSpace = _visualRoot != null ? _visualRoot : transform;
                Vector3 root = anchorSpace.TransformPoint(_cableLocalAnchors[i]);
                float len = _cableLengths[i];
                float phase = _cablePhases[i];
                float amp = _cableAmps[i] * (overload ? 1.85f : 1.0f);

                for (int s = 0; s < CableSegments; s++)
                {
                    float u = s / (float)(CableSegments - 1);
                    Vector3 p;
                    if (offline)
                    {
                        float droopX = root.x - u * len * 0.92f;
                        float droopY = Mathf.Max(_floorY + 0.05f, root.y - u * 1.4f);
                        p = new Vector3(droopX, droopY, 0f);
                    }
                    else
                    {
                        // Trailing tail cables drag straight across the floor behind the crouched torso
                        float dragX = root.x - u * len;
                        float wiggleY = Mathf.Sin(_cableTime * 3.8f + phase + u * 3.6f) * amp * u * (overload ? 1.4f : 0.45f);
                        float rawY = Mathf.Lerp(root.y, _floorY + 0.06f, Mathf.Pow(u, 0.55f)) + wiggleY;
                        if (overload)
                            rawY += Random.Range(-0.16f, 0.16f) * u;
                        float dragY = Mathf.Max(_floorY + 0.04f, rawY);
                        p = new Vector3(dragX, dragY, 0f);
                    }
                    lr.SetPosition(s, p);
                }
            }
        }

        private void SetCablesColorScale(float scale)
        {
            if (_cables == null) return;
            Color deadGray = new Color(0.14f, 0.13f, 0.11f, 1f);
            for (int i = 0; i < _cables.Length; i++)
            {
                LineRenderer lr = _cables[i];
                if (lr == null) continue;
                Color c = Color.Lerp(deadGray, _cableBaseColors[i], scale);
                lr.startColor = c;
                lr.endColor = Color.Lerp(c, RetroPalette.ScreenBg, 0.30f);
            }
        }

        private void UpdateOffline(float dt)
        {
            _residualSparkTimer -= dt;
            if (_residualSparkTimer <= 0f)
            {
                _residualSparkTimer = Random.Range(1.0f, 1.55f);
                RetroVfxManager.Instance?.PlayBossChaseSpark(transform.position + new Vector3(Random.Range(-3.0f, 3.8f), Random.Range(0.4f, 3.8f), 0f));
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private void TryKillPlayer(Collider2D other)
        {
            if (State != BossState.Chasing) return;
            if (other == null || other.GetComponent<RetroPlayerController>() == null) return;
            GameManager.Instance?.OnPlayerDeath();
        }

        public void BeginPowerDownFraming(float exitX)
        {
            State = BossState.PoweringDown;
            DisableLaserImmediate();
            if (_killCollider != null)
                _killCollider.enabled = false;

            float idealX = Mathf.Clamp(transform.position.x, exitX - 11.2f, exitX - 9.0f);
            if (idealX - transform.position.x > 18f)
                idealX = transform.position.x + 12f;

            float searchFromY = Mathf.Max(transform.position.y + 4.0f, _levelBounds.min.y + 8.0f);
            Vector3 safeTarget;
            if (!FindSafeBossSpawnPos(idealX, searchFromY, transform.position.y, exitX - 8.5f, out safeTarget))
            {
                float fallbackY = SampleGroundHeight(transform.position.x, searchFromY);
                safeTarget = new Vector3(transform.position.x, fallbackY, 0f);
            }

            _framingStartPos = transform.position;
            _framingTargetPos = safeTarget;
            _floorY = safeTarget.y;
        }

        public IEnumerator MoveToFramingSpotRoutine(float duration)
        {
            float elapsed = 0f;
            duration = Mathf.Max(0.05f, duration);
            while (elapsed < duration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - (1f - u) * (1f - u);
                transform.position = Vector3.Lerp(_framingStartPos, _framingTargetPos, ease);
                _crawlPhase += dt * 0.45f;
                UpdateCrawlGaitAndArms(transform.position.y, playImpacts: false);
                UpdateCables(dt, overload: false, offline: false);
                if (_torsoSr != null)
                    _torsoSr.sprite = (Mathf.FloorToInt(elapsed * 12f) % 2 == 0) ? _sprites.Torso0 : (_sprites.Torso1 != null ? _sprites.Torso1 : _sprites.Torso0);
                yield return null;
            }
            transform.position = _framingTargetPos;
            PoseIdleArms();
            UpdateCables(0f, overload: false, offline: false);
        }

        public IEnumerator PlayPowerDownCutsceneRoutine()
        {
            // Phase A: Violent short-circuit overload & spasms (1.45s)
            RetroAudioManager.Instance?.PlayBossPowerDown();
            const float overloadDur = 1.45f;
            float[] burstTimes = { 0.05f, 0.34f, 0.66f, 0.98f, 1.24f, 1.38f };
            float[] burstShake = { 0.12f, 0.15f, 0.18f, 0.21f, 0.24f, 0.26f };
            int nextBurst = 0;
            float elapsed = 0f;

            while (elapsed < overloadDur)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / overloadDur);

                if (_visualRoot != null)
                {
                    float jitter = Mathf.Lerp(0.18f, 0.04f, u);
                    _visualRoot.localPosition = new Vector3(Random.Range(-jitter, jitter), Random.Range(-jitter * 0.6f, jitter * 0.6f), 0f);
                    _visualRoot.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-2.5f, 2.5f));
                }

                int step = Mathf.FloorToInt(elapsed * 20f) % 4;
                if (_torsoSr != null)
                {
                    _torsoSr.sprite = step == 0 || step == 2
                        ? (_sprites.TorsoPowerDown != null ? _sprites.TorsoPowerDown : _sprites.Torso0)
                        : (step == 1 ? (_sprites.Torso1 != null ? _sprites.Torso1 : _sprites.Torso0) : (_sprites.TorsoDead != null ? _sprites.TorsoDead : _sprites.Torso0));
                    _torsoSr.color = step == 0 ? RetroPalette.AmberBright : (step == 2 ? RetroPalette.CrimsonHazard : Color.white);
                }
                if (_skullSr != null)
                {
                    _skullSr.sprite = step == 0 || step == 2
                        ? (_sprites.SkullPowerDown != null ? _sprites.SkullPowerDown : _sprites.SkullUpper)
                        : (step == 3 ? (_sprites.SkullDead != null ? _sprites.SkullDead : _sprites.SkullUpper) : _sprites.SkullUpper);
                    _skullSr.color = step == 0 ? RetroPalette.AmberBright : (step == 2 ? RetroPalette.CrimsonHazard : Color.white);
                }

                if (_headPivot != null)
                {
                    _headPivot.localPosition = HeadPivotLocal;
                    _headPivot.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-7f, 8f));
                }
                if (_jawPivot != null)
                    _jawPivot.localRotation = Quaternion.Euler(0f, 0f, -10f + Random.Range(-10f, 6f));

                // Spasming giant bone-steel arms splayed forward
                if (_visualRoot != null)
                {
                    Vector3 fS = _visualRoot.TransformPoint(TorsoShoulderFarLocal);
                    Vector3 nS = _visualRoot.TransformPoint(TorsoShoulderNearLocal);
                    Vector3 fH = new Vector3(transform.position.x + 6.05f + Random.Range(-0.24f, 0.24f), _floorY + HandGroundOffsetY - 0.14f + Random.Range(0f, 0.42f), 0f);
                    Vector3 nH = new Vector3(transform.position.x + 4.70f + Random.Range(-0.24f, 0.24f), _floorY + HandGroundOffsetY - 0.14f + Random.Range(0f, 0.36f), 0f);
                    SolveTwoBoneIK(ref _farArm, fS, fH, Random.Range(-22f, 8f));
                    SolveTwoBoneIK(ref _nearArm, nS, nH, Random.Range(-20f, 10f));
                }

                Color deadArmTint = new Color(0.32f, 0.34f, 0.30f, 1f);
                SetArmTint(ref _farArm, Color.Lerp(FarArmTint, deadArmTint * 0.72f, u));
                SetArmTint(ref _nearArm, Color.Lerp(Color.white, deadArmTint, u));

                SetCablesColorScale(Mathf.Lerp(1f, 0.20f, u));
                UpdateCables(dt, overload: true, offline: false);

                if (elapsed >= 1.20f)
                {
                    if (_reactorGlowSr != null) _reactorGlowSr.enabled = false;
                    if (_brainGlowSr != null) _brainGlowSr.enabled = false;
                    SetEyeGlowState(false, Color.clear);
                    if (_mouthCannonGlowSr != null) _mouthCannonGlowSr.enabled = false;
                }
                else
                {
                    bool lit = (Mathf.FloorToInt(elapsed * 26f) % 3) != 0;
                    if (_reactorGlowSr != null)
                    {
                        _reactorGlowSr.enabled = _sprites.Glow != null && lit;
                        _reactorGlowSr.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, Mathf.Lerp(0.55f, 0.18f, u));
                    }
                    if (_brainGlowSr != null)
                    {
                        _brainGlowSr.enabled = _sprites.Glow != null && lit;
                        _brainGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberBright, Mathf.Lerp(0.75f, 0.16f, u));
                    }
                    SetEyeGlowState(_sprites.Glow != null && lit, RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, Mathf.Lerp(0.80f, 0.22f, u)));
                    if (_mouthCannonGlowSr != null)
                    {
                        _mouthCannonGlowSr.enabled = _sprites.Glow != null && lit;
                        _mouthCannonGlowSr.color = RetroPalette.WithAlpha(RetroPalette.AmberBright, Mathf.Lerp(0.70f, 0.20f, u));
                    }
                }

                while (nextBurst < burstTimes.Length && elapsed >= burstTimes[nextBurst])
                {
                    Vector3 burstOffset = new Vector3(Random.Range(-3.2f, 4.2f), Random.Range(0.6f, 5.5f), 0f);
                    RetroVfxManager.Instance?.PlayBossPowerDownBurst(transform.position + burstOffset);
                    if (_cables != null)
                    {
                        int ci = Random.Range(0, _cables.Length);
                        RetroVfxManager.Instance?.PlayBossChaseSpark(_cables[ci].GetPosition(CableSegments - 1));
                    }
                    RetroCameraRig.Instance?.Shake(burstShake[nextBurst], 0.18f);
                    nextBurst++;
                }

                yield return null;
            }

            // Phase B: Hydraulic pressure loss -> massive collapse slamming flat onto the sanctuary floor (0.80s)
            if (_torsoSr != null)
            {
                _torsoSr.sprite = _sprites.TorsoDead != null ? _sprites.TorsoDead : _sprites.Torso0;
                _torsoSr.color = Color.white;
            }
            if (_skullSr != null)
            {
                _skullSr.sprite = _sprites.SkullDead != null ? _sprites.SkullDead : _sprites.SkullUpper;
                _skullSr.color = Color.white;
            }
            if (_jawSr != null)
            {
                _jawSr.sprite = _sprites.JawDead != null ? _sprites.JawDead : _sprites.Jaw;
                _jawSr.color = Color.white;
            }
            Color coldIron = new Color(0.36f, 0.37f, 0.32f, 1f);
            SetArmTint(ref _farArm, coldIron * 0.68f);
            SetArmTint(ref _nearArm, coldIron);

            if (_reactorGlowSr != null) _reactorGlowSr.enabled = false;
            if (_brainGlowSr != null) _brainGlowSr.enabled = false;
            SetEyeGlowState(false, Color.clear);
            if (_mouthCannonGlowSr != null) _mouthCannonGlowSr.enabled = false;
            SetCablesColorScale(0f);

            const float collapseDur = 0.80f;
            elapsed = 0f;
            bool thudPlayed = false;

            Vector3 startFarHand = _farArm.HandTr != null ? _farArm.HandTr.position : new Vector3(transform.position.x + 5.85f, _floorY + HandGroundOffsetY, 0f);
            Vector3 startNearHand = _nearArm.HandTr != null ? _nearArm.HandTr.position : new Vector3(transform.position.x + 4.75f, _floorY + HandGroundOffsetY, 0f);
            Vector3 endFarHand = new Vector3(transform.position.x + 6.25f, _floorY + HandGroundOffsetY - 0.05f, 0f);
            Vector3 endNearHand = new Vector3(transform.position.x + 4.95f, _floorY + HandGroundOffsetY - 0.05f, 0f);

            while (elapsed < collapseDur)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / collapseDur);
                float slam = Mathf.Clamp01(u / 0.55f);
                float easeSlam = slam * slam;

                if (_visualRoot != null)
                {
                    float sinkY = Mathf.Lerp(0f, -0.24f, easeSlam);
                    float bodyTilt = Mathf.Lerp(0f, -3.5f, easeSlam);
                    _visualRoot.localPosition = new Vector3(0f, sinkY, 0f);
                    _visualRoot.localRotation = Quaternion.Euler(0f, 0f, bodyTilt);
                }

                if (_headPivot != null)
                {
                    _headPivot.localPosition = HeadPivotLocal + new Vector3(0f, Mathf.Lerp(0f, -0.26f, easeSlam), 0f);
                    float headDrop = Mathf.Lerp(0f, -14f, easeSlam);
                    _headPivot.localRotation = Quaternion.Euler(0f, 0f, headDrop);
                }
                if (_jawPivot != null)
                {
                    float jawDrop = Mathf.Lerp(-4f, -12f, easeSlam);
                    _jawPivot.localRotation = Quaternion.Euler(0f, 0f, jawDrop);
                }

                if (_visualRoot != null)
                {
                    Vector3 fS = _visualRoot.TransformPoint(TorsoShoulderFarLocal);
                    Vector3 nS = _visualRoot.TransformPoint(TorsoShoulderNearLocal);
                    SolveTwoBoneIK(ref _farArm, fS, Vector3.Lerp(startFarHand, endFarHand, easeSlam), Mathf.Lerp(-12f, -4f, easeSlam));
                    SolveTwoBoneIK(ref _nearArm, nS, Vector3.Lerp(startNearHand, endNearHand, easeSlam), Mathf.Lerp(-10f, -2f, easeSlam));
                }

                UpdateCables(dt, overload: false, offline: true);

                if (!thudPlayed && u >= 0.55f)
                {
                    thudPlayed = true;
                    RetroAudioManager.Instance?.PlayBossShutdownThud();
                    RetroCameraRig.Instance?.Shake(0.36f, 0.30f);
                    RetroVfxManager.Instance?.PlayBossCollapseImpact(new Vector3(transform.position.x + 2.4f, _floorY + 0.1f, 0f));
                    RetroVfxManager.Instance?.PlayBossCollapseImpact(new Vector3(transform.position.x + 5.6f, _floorY + 0.1f, 0f));
                }

                yield return null;
            }

            UpdateCables(0f, overload: false, offline: true);
            State = BossState.Offline;
            _residualSparkTimer = 0.9f;
        }
    }
}
