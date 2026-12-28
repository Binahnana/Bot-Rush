using UnityEngine;
using UnityEngine.InputSystem;

namespace Phosphor94
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class RetroPlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform _visualRoot;
        [SerializeField] private SpriteRenderer _visualRenderer;
        [SerializeField] private LayerMask _groundMask;

        [Header("Sprites (16x16, 16 PPU)")]
        [SerializeField] private Sprite _idle0;
        [SerializeField] private Sprite _idle1;
        [SerializeField] private Sprite[] _runFrames;
        [SerializeField] private Sprite _jumpSprite;
        [SerializeField] private Sprite _fallSprite;
        [SerializeField] private Sprite _wallSprite;
        [SerializeField] private Sprite _dashSprite;

        [Header("Horizontal Movement")]
        [SerializeField] private float _maxRunSpeed = 7.6f;
        [SerializeField] private float _groundAccel = 68f;
        [SerializeField] private float _groundDecel = 72f;
        [SerializeField] private float _airAccel = 48f;
        [SerializeField] private float _airDecel = 26f;

        [Header("Jump & Gravity")]
        [SerializeField] private float _jumpVelocity = 16.8f;
        [SerializeField] private float _gravity = 42f;
        [SerializeField] private float _fallGravityMult = 1.55f;
        [SerializeField] private float _apexThreshold = 1.8f;
        [SerializeField] private float _apexGravityMult = 0.5f;
        [SerializeField] private float _apexSpeedBoost = 1.08f;
        [SerializeField] private float _maxFallSpeed = 19f;
        [SerializeField] private float _coyoteTime = 0.11f;
        [SerializeField] private float _jumpBufferTime = 0.12f;
        [SerializeField] private float _jumpCutMult = 0.48f;

        [Header("Wall Slide & Wall Jump")]
        [SerializeField] private float _wallSlideSpeed = 3.2f;
        [SerializeField] private Vector2 _wallJumpVelocity = new Vector2(10.5f, 16.5f);
        [SerializeField] private float _wallJumpLockTime = 0.12f;

        [Header("8-Way Dash")]
        [SerializeField] private float _dashSpeed = 20f;
        [SerializeField] private float _dashDuration = 0.14f;
        [SerializeField] private float _dashCooldown = 0.16f;
        [SerializeField] private float _dashHitstop = 0.045f;

        public bool CanDash => _canDash;
        public bool IsDashing => _dashTimer > 0f;
        public bool IsGrounded => _isGrounded;
        public int FacingDir => _facingDir;
        public bool IsControlEnabled { get; private set; } = false;

        private Rigidbody2D _rb;
        private BoxCollider2D _col;

        private bool _isGrounded;
        private bool _wasGrounded;
        private int _wallDir; // -1 left wall, +1 right wall, 0 none
        private bool _isWallSliding;
        private int _facingDir = 1;

        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _wallCoyoteTimer;
        private int _lastWallDir;
        private float _wallJumpLockTimer;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private Vector2 _dashDir = Vector2.right;
        private bool _canDash = true;
        private bool _prevCanDash = true;
        private float _dashRestoreFlashTimer;
        private float _afterimageTimer;
        private float _wallSparkTimer;
        private float _animTimer;

        private Vector3 _visualScale = Vector3.one;
        private Vector2 _moveInput;
        private bool _jumpHeld;
        private bool _jumpPressedBuffered;
        private bool _jumpReleasedThisFrame;
        private bool _dashPressedBuffered;

        // Debug / automation input hook (disabled by default)
        private bool _debugInputActive;
        private Vector2 _debugMove;
        private bool _debugJumpPressed;
        private bool _debugDashPressed;

        private PlayerAfterimage[] _afterimagePool;
        private int _afterimageIndex;
        private bool _isDead;
        private readonly Collider2D[] _hitBuffer = new Collider2D[8];
        private ContactFilter2D _groundFilter;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _col = GetComponent<BoxCollider2D>();

            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.gravityScale = 0f; // Explicit precision gravity in FixedUpdate
            _rb.freezeRotation = true;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            if (_groundMask.value == 0)
            {
                int groundLayer = LayerMask.NameToLayer("Ground");
                if (groundLayer >= 0) _groundMask = 1 << groundLayer;
            }

            _groundFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = _groundMask,
                useTriggers = false
            };

            if (_visualRoot == null)
            {
                Transform child = transform.Find("VisualRoot");
                if (child != null) _visualRoot = child;
            }
            if (_visualRenderer == null && _visualRoot != null)
            {
                _visualRenderer = _visualRoot.GetComponent<SpriteRenderer>();
            }

            BuildAfterimagePool();
            ApplySpriteColor();
        }

        private void BuildAfterimagePool()
        {
            GameObject poolRoot = new GameObject("PlayerAfterimagePool");
            _afterimagePool = new PlayerAfterimage[8];
            for (int i = 0; i < _afterimagePool.Length; i++)
            {
                GameObject go = new GameObject($"Afterimage_{i}");
                go.transform.SetParent(poolRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 14;
                _afterimagePool[i] = go.AddComponent<PlayerAfterimage>();
            }
        }

        public void SetControlEnabled(bool enabled)
        {
            IsControlEnabled = enabled;
            if (!enabled)
            {
                _moveInput = Vector2.zero;
                _jumpHeld = false;
                _jumpPressedBuffered = false;
                _dashPressedBuffered = false;
            }
        }

        public void SetDebugInput(float moveX, float moveY, bool jumpPressed, bool dashPressed)
        {
            _debugInputActive = true;
            _debugMove = new Vector2(Mathf.Clamp(moveX, -1f, 1f), Mathf.Clamp(moveY, -1f, 1f));
            _debugJumpPressed = jumpPressed;
            _debugDashPressed = dashPressed;
        }

        public void ClearDebugInput()
        {
            _debugInputActive = false;
            _debugMove = Vector2.zero;
            _debugJumpPressed = false;
            _debugDashPressed = false;
        }

        public void RestoreDash()
        {
            if (!_canDash)
            {
                _dashRestoreFlashTimer = 0.14f;
            }
            _canDash = true;
            _dashCooldownTimer = 0f;
            ApplySpriteColor();
        }

        public void ApplyBounce(float velocityY)
        {
            _dashTimer = 0f;
            _wallJumpLockTimer = 0f;
            Vector2 v = _rb.linearVelocity;
            v.y = velocityY;
            _rb.linearVelocity = v;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            RestoreDash();
            SetSquash(0.72f, 1.32f);
        }

        public void ResetForSpawn(Vector3 spawnPos)
        {
            _isDead = false;
            transform.position = spawnPos;
            _rb.linearVelocity = Vector2.zero;
            _dashTimer = 0f;
            _dashCooldownTimer = 0f;
            _coyoteTimer = 0f;
            _wallCoyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _wallJumpLockTimer = 0f;
            _isWallSliding = false;
            _canDash = true;
            _prevCanDash = true;
            _dashRestoreFlashTimer = 0f;
            _visualScale = Vector3.one;
            if (_visualRoot != null)
            {
                _visualRoot.gameObject.SetActive(true);
                _visualRoot.localScale = Vector3.one;
            }
            _col.enabled = true;
            _rb.simulated = true;
            ApplySpriteColor();
        }

        public void SetDeadVisual()
        {
            _isDead = true;
            _rb.linearVelocity = Vector2.zero;
            _rb.simulated = false;
            _col.enabled = false;
            if (_visualRoot != null)
                _visualRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_isDead) return;

            if (Time.timeScale > 0f && IsControlEnabled)
            {
                ReadInput();
            }
            else if (_debugInputActive && IsControlEnabled)
            {
                ReadInput();
            }

            UpdateTimers(Time.deltaTime);
            UpdateVisuals(Time.deltaTime);
        }

        private void ReadInput()
        {
            if (_debugInputActive)
            {
                _moveInput = _debugMove;
                _jumpHeld = _debugJumpPressed;
                if (_debugJumpPressed) _jumpPressedBuffered = true;
                if (_debugDashPressed) _dashPressedBuffered = true;
                _debugJumpPressed = false;
                _debugDashPressed = false;
                return;
            }

            float mx = 0f;
            float my = 0f;
            bool jumpDown = false;
            bool jumpHeld = false;
            bool jumpUp = false;
            bool dashDown = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mx -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mx += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) my -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) my += 1f;

                if (kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame)
                    jumpDown = true;
                if (kb.spaceKey.isPressed || kb.zKey.isPressed || kb.jKey.isPressed)
                    jumpHeld = true;
                if (kb.spaceKey.wasReleasedThisFrame || kb.zKey.wasReleasedThisFrame || kb.jKey.wasReleasedThisFrame)
                    jumpUp = true;

                if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame ||
                    kb.xKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame)
                    dashDown = true;
            }

            Gamepad gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 stick = gp.leftStick.ReadValue();
                Vector2 dpad = gp.dpad.ReadValue();
                if (Mathf.Abs(mx) < 0.01f)
                {
                    if (Mathf.Abs(dpad.x) > 0.25f) mx = Mathf.Sign(dpad.x);
                    else if (Mathf.Abs(stick.x) > 0.3f) mx = Mathf.Sign(stick.x);
                }
                if (Mathf.Abs(my) < 0.01f)
                {
                    if (Mathf.Abs(dpad.y) > 0.25f) my = Mathf.Sign(dpad.y);
                    else if (Mathf.Abs(stick.y) > 0.3f) my = Mathf.Sign(stick.y);
                }

                if (gp.buttonSouth.wasPressedThisFrame) jumpDown = true;
                if (gp.buttonSouth.isPressed) jumpHeld = true;
                if (gp.buttonSouth.wasReleasedThisFrame) jumpUp = true;

                if (gp.buttonWest.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame || gp.rightTrigger.wasPressedThisFrame)
                    dashDown = true;
            }

            _moveInput = new Vector2(Mathf.Clamp(mx, -1f, 1f), Mathf.Clamp(my, -1f, 1f));
            _jumpHeld = jumpHeld;
            if (jumpDown)
            {
                _jumpPressedBuffered = true;
                _jumpBufferTimer = _jumpBufferTime;
            }
            if (jumpUp)
                _jumpReleasedThisFrame = true;
            if (dashDown)
                _dashPressedBuffered = true;
        }

        private void UpdateTimers(float dt)
        {
            if (_jumpBufferTimer > 0f)
                _jumpBufferTimer -= dt;
            if (_coyoteTimer > 0f)
                _coyoteTimer -= dt;
            if (_wallCoyoteTimer > 0f)
                _wallCoyoteTimer -= dt;
            if (_wallJumpLockTimer > 0f)
                _wallJumpLockTimer -= dt;
            if (_dashCooldownTimer > 0f)
                _dashCooldownTimer -= dt;
            if (_dashRestoreFlashTimer > 0f)
                _dashRestoreFlashTimer -= dt;
        }

        private void FixedUpdate()
        {
            if (_isDead || !_rb.simulated) return;

            CheckSurroundings();

            if (_moveInput.x > 0.1f && _wallJumpLockTimer <= 0f && _dashTimer <= 0f) _facingDir = 1;
            else if (_moveInput.x < -0.1f && _wallJumpLockTimer <= 0f && _dashTimer <= 0f) _facingDir = -1;

            if (_jumpPressedBuffered)
            {
                _jumpBufferTimer = _jumpBufferTime;
                _jumpPressedBuffered = false;
            }

            // Trigger dash
            if (_dashPressedBuffered)
            {
                _dashPressedBuffered = false;
                if (_canDash && _dashCooldownTimer <= 0f && _dashTimer <= 0f && IsControlEnabled)
                {
                    StartDash();
                }
            }

            Vector2 vel = _rb.linearVelocity;

            if (_dashTimer > 0f)
            {
                _dashTimer -= Time.fixedDeltaTime;
                vel = _dashDir * _dashSpeed;

                _afterimageTimer -= Time.fixedDeltaTime;
                if (_afterimageTimer <= 0f)
                {
                    _afterimageTimer = 0.028f;
                    SpawnAfterimage();
                }

                if (_dashTimer <= 0f)
                {
                    // Carry smooth momentum out of dash
                    vel.x = Mathf.Clamp(vel.x, -_maxRunSpeed * 1.15f, _maxRunSpeed * 1.15f);
                    if (vel.y > 0f) vel.y *= 0.52f;
                }

                _rb.linearVelocity = vel;
                _jumpReleasedThisFrame = false;
                return;
            }

            // Horizontal movement
            float targetSpeed = IsControlEnabled ? _moveInput.x * _maxRunSpeed : 0f;
            if (!_isGrounded && Mathf.Abs(vel.y) < _apexThreshold)
                targetSpeed *= _apexSpeedBoost;

            if (_wallJumpLockTimer <= 0f)
            {
                float accel = _isGrounded
                    ? (Mathf.Abs(targetSpeed) > 0.01f ? _groundAccel : _groundDecel)
                    : (Mathf.Abs(targetSpeed) > 0.01f ? _airAccel : _airDecel);

                // Extra crisp turn-around snap
                if (Mathf.Abs(targetSpeed) > 0.01f && Mathf.Sign(targetSpeed) != Mathf.Sign(vel.x) && Mathf.Abs(vel.x) > 0.5f)
                    accel *= 1.35f;

                vel.x = Mathf.MoveTowards(vel.x, targetSpeed, accel * Time.fixedDeltaTime);
            }

            // Ground / coyote jump
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && IsControlEnabled)
            {
                vel.y = _jumpVelocity;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                _isGrounded = false;
                SetSquash(0.76f, 1.28f);
                RetroAudioManager.Instance?.PlayJump();
                RetroVfxManager.Instance?.PlayJumpPuff(transform.position);
            }
            // Wall jump
            else if (_jumpBufferTimer > 0f && !_isGrounded && (_wallDir != 0 || _wallCoyoteTimer > 0f) && IsControlEnabled)
            {
                int wDir = _wallDir != 0 ? _wallDir : _lastWallDir;
                vel.x = -wDir * _wallJumpVelocity.x;
                vel.y = _wallJumpVelocity.y;
                _facingDir = -wDir;
                _wallJumpLockTimer = _wallJumpLockTime;
                _jumpBufferTimer = 0f;
                _wallCoyoteTimer = 0f;
                SetSquash(0.76f, 1.26f);
                RetroAudioManager.Instance?.PlayWallJump();
                RetroVfxManager.Instance?.PlayJumpPuff(transform.position);
            }

            // Jump cut when releasing early while ascending
            if (_jumpReleasedThisFrame)
            {
                _jumpReleasedThisFrame = false;
                if (vel.y > 0f)
                {
                    vel.y *= _jumpCutMult;
                }
            }

            // Wall slide
            _isWallSliding = !_isGrounded && _wallDir != 0 && vel.y < 0f &&
                             ((_wallDir > 0 && _moveInput.x > 0.05f) || (_wallDir < 0 && _moveInput.x < -0.05f));

            // Gravity
            float grav = _gravity;
            if (Mathf.Abs(vel.y) < _apexThreshold && !_isGrounded)
            {
                grav *= _apexGravityMult;
            }
            else if (vel.y < 0f)
            {
                grav *= _fallGravityMult;
            }

            vel.y -= grav * Time.fixedDeltaTime;

            if (_isWallSliding)
            {
                if (vel.y < -_wallSlideSpeed)
                    vel.y = -_wallSlideSpeed;

                _wallSparkTimer -= Time.fixedDeltaTime;
                if (_wallSparkTimer <= 0f)
                {
                    _wallSparkTimer = 0.075f;
                    RetroVfxManager.Instance?.PlayWallSlideSpark(transform.position, _wallDir);
                }
            }
            else if (vel.y < -_maxFallSpeed)
            {
                vel.y = -_maxFallSpeed;
            }

            _rb.linearVelocity = vel;
        }

        private void StartDash()
        {
            Vector2 dir = _moveInput;
            if (dir.sqrMagnitude < 0.04f)
            {
                dir = new Vector2(_facingDir, 0f);
            }
            else
            {
                // Snap cleanly to 8 directions
                float sx = Mathf.Abs(dir.x) > 0.25f ? Mathf.Sign(dir.x) : 0f;
                float sy = Mathf.Abs(dir.y) > 0.25f ? Mathf.Sign(dir.y) : 0f;
                dir = new Vector2(sx, sy);
                if (dir.sqrMagnitude < 0.01f)
                    dir = new Vector2(_facingDir, 0f);
                dir.Normalize();
            }

            _dashDir = dir;
            _dashTimer = _dashDuration;
            _dashCooldownTimer = _dashDuration + _dashCooldown;
            _canDash = false;
            _afterimageTimer = 0f;
            if (Mathf.Abs(dir.x) > 0.1f) _facingDir = dir.x > 0f ? 1 : -1;

            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
                SetSquash(1.34f, 0.72f);
            else
                SetSquash(0.72f, 1.34f);

            SpawnAfterimage();
            GameManager.Instance?.TriggerHitstop(_dashHitstop);
            RetroCameraRig.Instance?.Shake(0.18f, 0.14f);
            RetroAudioManager.Instance?.PlayDash();
            RetroVfxManager.Instance?.PlayDashBurst(transform.position, _dashDir);
            ApplySpriteColor();
        }

        private void SpawnAfterimage()
        {
            if (_afterimagePool == null || _visualRenderer == null || _visualRenderer.sprite == null)
                return;

            var img = _afterimagePool[_afterimageIndex];
            _afterimageIndex = (_afterimageIndex + 1) % _afterimagePool.Length;
            Color c = RetroPalette.WithAlpha(RetroPalette.PhosphorMain, 0.58f);
            img.Show(_visualRenderer.sprite, transform.position, _visualRenderer.flipX, _visualScale, c, 0.18f);
        }

        private void CheckSurroundings()
        {
            _wasGrounded = _isGrounded;
            Bounds b = _col.bounds;
            _groundFilter.layerMask = _groundMask;
            _groundFilter.useLayerMask = true;
            _groundFilter.useTriggers = false;

            // Ground check directly under feet (strictly ignoring triggers!)
            Vector2 groundOrigin = new Vector2(b.center.x, b.min.y - 0.05f);
            Vector2 groundSize = new Vector2(b.size.x * 0.86f, 0.10f);
            int groundCount = Physics2D.OverlapBox(groundOrigin, groundSize, 0f, _groundFilter, _hitBuffer);
            _isGrounded = groundCount > 0 && _rb.linearVelocity.y <= 0.15f;

            if (_isGrounded)
            {
                _coyoteTimer = _coyoteTime;
                if (!_wasGrounded)
                {
                    SetSquash(1.26f, 0.78f);
                    RetroAudioManager.Instance?.PlayLand();
                    RetroVfxManager.Instance?.PlayLandPuff(transform.position);
                }

                if (_dashTimer <= 0f)
                {
                    if (!_canDash)
                    {
                        _dashRestoreFlashTimer = 0.14f;
                    }
                    _canDash = true;
                }
            }

            // Wall check left & right (strictly ignoring triggers!)
            Vector2 sideSize = new Vector2(0.09f, b.size.y * 0.74f);
            bool hitRight = Physics2D.OverlapBox(new Vector2(b.max.x + 0.05f, b.center.y), sideSize, 0f, _groundFilter, _hitBuffer) > 0;
            bool hitLeft = Physics2D.OverlapBox(new Vector2(b.min.x - 0.05f, b.center.y), sideSize, 0f, _groundFilter, _hitBuffer) > 0;

            _wallDir = hitRight ? 1 : (hitLeft ? -1 : 0);
            if (_wallDir != 0 && !_isGrounded)
            {
                _lastWallDir = _wallDir;
                _wallCoyoteTimer = 0.10f;
            }
        }

        private void SetSquash(float sx, float sy)
        {
            _visualScale = new Vector3(sx, sy, 1f);
        }

        private void UpdateVisuals(float dt)
        {
            if (_visualRoot == null || _visualRenderer == null) return;

            _visualScale = Vector3.Lerp(_visualScale, Vector3.one, 1f - Mathf.Exp(-18f * dt));
            _visualRoot.localScale = _visualScale;
            _visualRenderer.flipX = _facingDir < 0;

            _animTimer += dt;
            Vector2 v = _rb.linearVelocity;

            if (_dashTimer > 0f && _dashSprite != null)
            {
                _visualRenderer.sprite = _dashSprite;
            }
            else if (_isWallSliding && _wallSprite != null)
            {
                _visualRenderer.sprite = _wallSprite;
            }
            else if (!_isGrounded)
            {
                if (v.y >= 0f && _jumpSprite != null)
                    _visualRenderer.sprite = _jumpSprite;
                else if (_fallSprite != null)
                    _visualRenderer.sprite = _fallSprite;
            }
            else if (Mathf.Abs(v.x) > 0.45f && _runFrames != null && _runFrames.Length > 0)
            {
                int idx = Mathf.FloorToInt(_animTimer * 12f) % _runFrames.Length;
                _visualRenderer.sprite = _runFrames[idx];
            }
            else
            {
                _visualRenderer.sprite = (Mathf.FloorToInt(_animTimer * 3.2f) % 2 == 0)
                    ? _idle0
                    : (_idle1 != null ? _idle1 : _idle0);
            }

            if (_prevCanDash != _canDash || _dashRestoreFlashTimer > 0f)
            {
                ApplySpriteColor();
                _prevCanDash = _canDash;
            }
        }

        private void ApplySpriteColor()
        {
            if (_visualRenderer == null) return;

            if (_dashRestoreFlashTimer > 0f)
                _visualRenderer.color = RetroPalette.PhosphorBright;
            else if (_canDash)
                _visualRenderer.color = Color.white; // Sprite already painted with PhosphorMain
            else
                _visualRenderer.color = RetroPalette.PlayerSpent; // Clear amber-olive spent state
        }
    }
}
