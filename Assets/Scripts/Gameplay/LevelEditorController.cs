using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Phosphor94
{
    /// <summary>
    /// In-game retro CRT tilemap editor isolated exclusively to local custom maps,
    /// supporting create/save/switch/delete, direct playtest, and share-code export/import.
    /// Strict ASCII UI rendered with the native 8x8 DOS bitmap font and RetroPalette colors.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class LevelEditorController : MonoBehaviour
    {
        private sealed class PaletteSlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Action _onEnter;
            private Action _onExit;

            public void Init(Action onEnter, Action onExit)
            {
                _onEnter = onEnter;
                _onExit = onExit;
            }

            public void OnPointerEnter(PointerEventData eventData) => _onEnter?.Invoke();
            public void OnPointerExit(PointerEventData eventData) => _onExit?.Invoke();
        }

        private struct EditorSnapshot
        {
            public int Width;
            public int Height;
            public SectorTheme Theme;
            public char[] Cells;
        }

        private struct PaletteEntry
        {
            public char DefaultChar;
            public string Name;
            public bool IsRotateAction;

            public PaletteEntry(char ch, string name, bool isRotateAction = false)
            {
                DefaultChar = ch;
                Name = name;
                IsRotateAction = isRotateAction;
            }
        }

        private sealed class PaletteSlotUI
        {
            public RectTransform Root;
            public Image Border;
            public Image Bg;
            public Image Icon;
            public GameObject EraseCross;
            public Text ActionText;
            public char CurrentChar;
            public bool IsRotateAction;
        }

        [Header("Scene References")]
        [SerializeField] private SectorBuilder _sectorBuilder;
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private RetroCameraRig _cameraRig;
        [SerializeField] private MonitorBezelController _bezel;
        [SerializeField] private CrtGraphicRaycaster _crtRaycaster;
        [SerializeField] private CodeParallaxBackground _parallax;
        [SerializeField] private GameObject _editorUiRoot;
        [SerializeField] private Font _dosFont;
        [SerializeField] private Sprite _whiteSquare;

        private const int MinWidth = CustomMapRepository.MinWidth;
        private const int MaxWidth = CustomMapRepository.MaxWidth;
        private const int MinHeight = CustomMapRepository.MinHeight;
        private const int MaxHeight = CustomMapRepository.MaxHeight;
        private const int MaxUndoSteps = 50;
        private const float MinOrthoSize = 4.5f;
        private const string EditorKeyHintText = "左键:绘制 右键:擦除 WASD/中键:平移\nTAB:游玩 ^S:保存 ^V:导入 R:旋转";

        private static readonly PaletteEntry[] PaletteEntries =
        {
            new PaletteEntry('.', "橡皮擦"),
            new PaletteEntry('#', "实心砖"),
            new PaletteEntry('-', "单向板"),
            new PaletteEntry('M', "水平移动台"),
            new PaletteEntry('V', "垂直升降台"),
            new PaletteEntry('C', "碎裂平台"),
            new PaletteEntry('B', "弹跳垫"),
            new PaletteEntry('D', "冲刺晶核"),
            new PaletteEntry('^', "尖刺"),
            new PaletteEntry('Z', "竖激光A"),
            new PaletteEntry('z', "竖激光B"),
            new PaletteEntry('H', "横激光A"),
            new PaletteEntry('h', "横激光B"),
            new PaletteEntry('L', "炮塔"),
            new PaletteEntry('O', "横电锯"),
            new PaletteEntry('I', "竖电锯"),
            new PaletteEntry('G', "闸门0"),
            new PaletteEntry('X', "闸门1"),
            new PaletteEntry('P', "开关0"),
            new PaletteEntry('Q', "开关1"),
            new PaletteEntry('*', "星星"),
            new PaletteEntry('S', "出生点"),
            new PaletteEntry('K', "检查点"),
            new PaletteEntry('E', "终点门"),
            new PaletteEntry('@', "主机警卫"),
            new PaletteEntry(' ', "旋转", isRotateAction: true)
        };

        private bool _isOpen;
        private bool _isInPlaytest;
        private bool _uiBuilt;
        private string _currentMapId;
        private string _mapName = "自定义_01";
        private SectorTheme _theme = SectorTheme.PhosphorGreen;
        private bool _isDirty;

        private int _width = CustomMapRepository.DefaultWidth;
        private int _height = CustomMapRepository.DefaultHeight;
        private char[,] _grid;

        private readonly List<EditorSnapshot> _undoStack = new List<EditorSnapshot>();
        private readonly List<EditorSnapshot> _redoStack = new List<EditorSnapshot>();

        private char _activeBrush = '#';
        private int _selectedSlotIndex = 1;
        private int _hoveredSlotIndex = -1;

        private Vector3 _camPos = new Vector3(24.5f, 7.5f, -10f);
        private float _camOrthoSize = 8.5f;

        private bool _hasHoverCell;
        private Vector2Int _hoverCell; // x = col, y = row
        private bool _isDrawingLeft;
        private bool _isErasingRight;
        private bool _strokeUndoPushed;
        private bool _strokeChangedAny;
        private Vector2Int _lastPaintCell;
        private bool _isPanning;
        private Vector3 _panLastWorld;

        private float _toastTimer;
        private float _newConfirmTimer;
        private float _delConfirmTimer;
        private float _impConfirmTimer;
        private float _switchConfirmTimer;
        private int _pendingSwitchDelta;
        private float _exitConfirmTimer;
        private int _suppressHotkeyFrame = -1;
        private int _statSpawns;
        private int _statExits;
        private int _statStars;
        private int _statBosses;

        // World visuals
        private Transform _editorWorldRoot;
        private Transform _tilesRoot;
        private Transform _gridLinesRoot;
        private Transform _borderRoot;
        private SpriteRenderer[,] _tileRenderers;
        private readonly List<SpriteRenderer> _gridLinePool = new List<SpriteRenderer>();
        private SpriteRenderer[] _borderLines;
        private SpriteRenderer _cursorGhost;
        private SpriteRenderer[] _cursorBoxLines;

        // UI references
        private RectTransform _topBarRt;
        private RectTransform _bottomBarRt;
        private Text _mapTitleText;
        private Image _newBtnBorder;
        private Text _newBtnText;
        private Text _themeBtnText;
        private Image _saveBtnBorder;
        private Text _saveBtnText;
        private Text _widthText;
        private Text _heightText;
        private Text _undoBtnText;
        private Text _redoBtnText;
        private Image _delBtnBorder;
        private Text _delBtnText;
        private Image _impBtnBorder;
        private Text _impBtnText;
        private GameObject _normalStatusGroup;
        private Text _brushStatusText;
        private Text _coordStatusText;
        private Text _statsStatusText;
        private Text _toastText;
        private PaletteSlotUI[] _paletteSlots;

        public bool IsOpen => _isOpen;

        public void OpenEditor()
        {
            CustomMapRepository.EnsureLoaded();
            if (_crtRaycaster == null)
                _crtRaycaster = FindAnyObjectByType<CrtGraphicRaycaster>();
            if (_parallax == null)
                _parallax = FindAnyObjectByType<CodeParallaxBackground>();

            EnsureUiBuilt();
            EnsureWorldVisualsBuilt();

            _isInPlaytest = false;
            _isOpen = true;
            _suppressHotkeyFrame = Time.frameCount;
            ResetConfirmTimers();
            _toastTimer = 0f;

            if (_editorUiRoot != null) _editorUiRoot.SetActive(true);
            if (_editorWorldRoot != null) _editorWorldRoot.gameObject.SetActive(true);

            _cameraRig?.SetEditorMode(true);
            if (CustomMapRepository.MapCount > 0)
            {
                LoadCustomMapIntoEditor(CustomMapRepository.GetMap(0), fitCamera: true);
            }
            else
            {
                LoadNewBlankDraft(fitCamera: true);
            }

            _bezel?.SetKeyHintText(EditorKeyHintText);
            ShowToast("自定义地图编辑器 // TAB:游玩 ^S:保存", RetroPalette.PhosphorBright, 2.2f);
        }

        public void ReturnFromPlaytest()
        {
            _isInPlaytest = false;
            _isOpen = true;
            _suppressHotkeyFrame = Time.frameCount;
            _isDrawingLeft = false;
            _isErasingRight = false;
            _isPanning = false;
            _strokeUndoPushed = false;
            _strokeChangedAny = false;
            _hasHoverCell = false;
            _hoveredSlotIndex = -1;

            if (_editorUiRoot != null) _editorUiRoot.SetActive(true);
            if (_editorWorldRoot != null) _editorWorldRoot.gameObject.SetActive(true);

            _cameraRig?.SetEditorMode(true);
            _cameraRig?.SetEditorView(_camPos, _camOrthoSize);
            _parallax?.ApplyTheme(_theme);
            _bezel?.SetKeyHintText(EditorKeyHintText);
            UpdateCursorVisual();
            RefreshTopBar();
            RefreshStatusBar();
            ShowToast("已返回编辑器", RetroPalette.AmberBright, 1.2f);
        }

        private void OnDestroy()
        {
            if (_editorWorldRoot != null)
            {
                Destroy(_editorWorldRoot.gameObject);
                _editorWorldRoot = null;
            }
        }

        private void Update()
        {
            if (!_isOpen || _isInPlaytest) return;

            float dt = Time.unscaledDeltaTime;
            UpdateTimers(dt);

            Keyboard kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
            Mouse mouse = Mouse.current ?? InputSystem.GetDevice<Mouse>();

            if (kb != null && Time.frameCount > _suppressHotkeyFrame)
                HandleKeyboard(kb, dt);

            if (mouse != null && _isOpen && !_isInPlaytest)
                HandleMouse(mouse, kb);
        }

        private void ResetConfirmTimers()
        {
            _newConfirmTimer = 0f;
            _delConfirmTimer = 0f;
            _impConfirmTimer = 0f;
            _switchConfirmTimer = 0f;
            _pendingSwitchDelta = 0;
            _exitConfirmTimer = 0f;
        }

        private void UpdateTimers(float dt)
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer <= 0f)
                {
                    _toastTimer = 0f;
                    if (_toastText != null) _toastText.gameObject.SetActive(false);
                    if (_normalStatusGroup != null) _normalStatusGroup.SetActive(true);
                }
            }

            bool needTopBarRefresh = false;

            if (_newConfirmTimer > 0f)
            {
                _newConfirmTimer -= dt;
                if (_newConfirmTimer <= 0f)
                {
                    _newConfirmTimer = 0f;
                    needTopBarRefresh = true;
                }
            }

            if (_delConfirmTimer > 0f)
            {
                _delConfirmTimer -= dt;
                if (_delConfirmTimer <= 0f)
                {
                    _delConfirmTimer = 0f;
                    needTopBarRefresh = true;
                }
            }

            if (_impConfirmTimer > 0f)
            {
                _impConfirmTimer -= dt;
                if (_impConfirmTimer <= 0f)
                {
                    _impConfirmTimer = 0f;
                    needTopBarRefresh = true;
                }
            }

            if (_switchConfirmTimer > 0f)
            {
                _switchConfirmTimer -= dt;
                if (_switchConfirmTimer <= 0f)
                {
                    _switchConfirmTimer = 0f;
                    _pendingSwitchDelta = 0;
                }
            }

            if (_exitConfirmTimer > 0f)
            {
                _exitConfirmTimer -= dt;
                if (_exitConfirmTimer <= 0f)
                    _exitConfirmTimer = 0f;
            }

            if (needTopBarRefresh)
                RefreshTopBar();
        }

        private void HandleKeyboard(Keyboard kb, float dt)
        {
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            if (ctrl && kb.sKey.wasPressedThisFrame)
            {
                SaveCurrentMap();
                return;
            }
            if (ctrl && kb.cKey.wasPressedThisFrame)
            {
                CopyShareCode();
                return;
            }
            if (ctrl && kb.vKey.wasPressedThisFrame)
            {
                ImportShareCodeClicked();
                return;
            }
            if (ctrl && kb.zKey.wasPressedThisFrame)
            {
                if (shift) Redo();
                else Undo();
                return;
            }
            if (ctrl && kb.yKey.wasPressedThisFrame)
            {
                Redo();
                return;
            }

            if (kb.tabKey.wasPressedThisFrame || kb.f5Key.wasPressedThisFrame)
            {
                LaunchPlaytest();
                return;
            }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                TryExitToMenu();
                return;
            }
            if (kb.leftBracketKey.wasPressedThisFrame)
            {
                SwitchCustomMap(-1);
                return;
            }
            if (kb.rightBracketKey.wasPressedThisFrame)
            {
                SwitchCustomMap(1);
                return;
            }
            if (kb.rKey.wasPressedThisFrame && !ctrl)
            {
                RotateActiveBrush();
                return;
            }

            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame)
            {
                AdjustZoom(1.15f);
            }
            else if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame)
            {
                AdjustZoom(1f / 1.15f);
            }

            if (!ctrl)
            {
                float panX = 0f;
                float panY = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) panX -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) panX += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) panY -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) panY += 1f;

                if (Mathf.Abs(panX) > 0.01f || Mathf.Abs(panY) > 0.01f)
                {
                    float speed = _camOrthoSize * (shift ? 3.2f : 1.6f);
                    _camPos += new Vector3(panX, panY, 0f).normalized * (speed * dt);
                    ClampCameraPos();
                    _cameraRig?.SetEditorView(_camPos, _camOrthoSize);
                }
            }
        }

        private void HandleMouse(Mouse mouse, Keyboard kb)
        {
            Vector2 screenPos = mouse.position.ReadValue();
            bool validCrt = TryMapMouseToCrtAndWorld(screenPos, out Vector2 crtPt, out Vector3 worldPt);
            bool overUi = IsPointerOverEditorUi(crtPt);

            // Middle-mouse panning works anywhere inside CRT (even starting near edges)
            if (mouse.middleButton.wasPressedThisFrame && validCrt && !overUi)
            {
                _isPanning = true;
                _panLastWorld = worldPt;
            }
            if (_isPanning)
            {
                if (mouse.middleButton.isPressed && validCrt)
                {
                    Vector3 delta = _panLastWorld - worldPt;
                    _camPos += new Vector3(delta.x, delta.y, 0f);
                    ClampCameraPos();
                    _cameraRig?.SetEditorView(_camPos, _camOrthoSize);
                    // Re-sample world point after moving camera for crisp 1:1 tracking
                    TryMapMouseToCrtAndWorld(screenPos, out crtPt, out _panLastWorld);
                }
                else
                {
                    _isPanning = false;
                }
            }

            // Wheel zoom when not over UI
            float scrollY = mouse.scroll.ReadValue().y;
            if (!overUi && validCrt && Mathf.Abs(scrollY) > 0.01f)
            {
                float factor = scrollY > 0f ? (1f / 1.12f) : 1.12f;
                AdjustZoom(factor);
                TryMapMouseToCrtAndWorld(screenPos, out crtPt, out worldPt);
            }

            // Compute hover grid cell
            bool prevHover = _hasHoverCell;
            Vector2Int prevCell = _hoverCell;
            if (validCrt && !overUi && !_isPanning)
            {
                int col = Mathf.RoundToInt(worldPt.x);
                int worldY = Mathf.RoundToInt(worldPt.y);
                int row = _height - 1 - worldY;
                if (row >= 0 && row < _height && col >= 0 && col < _width)
                {
                    _hasHoverCell = true;
                    _hoverCell = new Vector2Int(col, row);
                }
                else
                {
                    _hasHoverCell = false;
                }
            }
            else
            {
                _hasHoverCell = false;
            }

            if (prevHover != _hasHoverCell || prevCell != _hoverCell)
            {
                UpdateCursorVisual();
                RefreshStatusBar();
            }

            bool alt = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);

            // End strokes on release
            if (_isDrawingLeft && !mouse.leftButton.isPressed)
            {
                _isDrawingLeft = false;
                EndStroke();
            }
            if (_isErasingRight && !mouse.rightButton.isPressed)
            {
                _isErasingRight = false;
                EndStroke();
            }

            // Alt+Left click eyedropper
            if (alt && mouse.leftButton.wasPressedThisFrame && _hasHoverCell && !overUi)
            {
                char picked = _grid[_hoverCell.y, _hoverCell.x];
                SelectBrushChar(picked, showMessage: true);
                RetroAudioManager.Instance?.PlayUiClick();
                return;
            }

            // Start strokes
            if (!_isPanning && !overUi && _hasHoverCell)
            {
                if (mouse.leftButton.wasPressedThisFrame && !_isErasingRight)
                {
                    BeginStroke();
                    _isDrawingLeft = true;
                    _lastPaintCell = _hoverCell;
                    ApplyBrushAt(_hoverCell.y, _hoverCell.x, _activeBrush);
                }
                else if (mouse.rightButton.wasPressedThisFrame && !_isDrawingLeft)
                {
                    BeginStroke();
                    _isErasingRight = true;
                    _lastPaintCell = _hoverCell;
                    ApplyBrushAt(_hoverCell.y, _hoverCell.x, '.');
                }
            }

            // Continue Bresenham stroke
            if (_hasHoverCell && (_isDrawingLeft || _isErasingRight))
            {
                char paintCh = _isErasingRight ? '.' : _activeBrush;
                if (_hoverCell != _lastPaintCell)
                {
                    PaintBresenham(_lastPaintCell, _hoverCell, paintCh);
                    _lastPaintCell = _hoverCell;
                }
            }
        }

        private bool TryMapMouseToCrtAndWorld(Vector2 screenPos, out Vector2 crtPt, out Vector3 worldPt)
        {
            crtPt = Vector2.zero;
            worldPt = Vector3.zero;
            if (_cameraRig == null || _cameraRig.Cam == null) return false;

            if (_crtRaycaster != null)
            {
                if (!_crtRaycaster.TryMapScreenPointToCrt(screenPos, out crtPt))
                    return false;
            }
            else
            {
                crtPt = screenPos;
            }

            worldPt = _cameraRig.Cam.ScreenToWorldPoint(new Vector3(crtPt.x, crtPt.y, 10f));
            return true;
        }

        private bool IsPointerOverEditorUi(Vector2 crtPt)
        {
            Camera uiCam = _cameraRig != null ? _cameraRig.Cam : null;
            if (_topBarRt != null && RectTransformUtility.RectangleContainsScreenPoint(_topBarRt, crtPt, uiCam))
                return true;
            if (_bottomBarRt != null && RectTransformUtility.RectangleContainsScreenPoint(_bottomBarRt, crtPt, uiCam))
                return true;
            return false;
        }

        private float GetMaxOrthoSize()
        {
            float aspect = (_cameraRig != null && _cameraRig.Cam != null) ? _cameraRig.Cam.aspect : (16f / 9f);
            float fitH = (_height + 6.0f) * 0.5f;
            float fitW = (_width + 2.5f) * 0.5f / Mathf.Max(0.5f, aspect);
            return Mathf.Max(16.0f, Mathf.Max(fitH, fitW) + 1.0f);
        }

        private void AdjustZoom(float factor)
        {
            _camOrthoSize = Mathf.Clamp(_camOrthoSize * factor, MinOrthoSize, GetMaxOrthoSize());
            ClampCameraPos();
            _cameraRig?.SetEditorView(_camPos, _camOrthoSize);
        }

        private void FitCameraToGrid()
        {
            float aspect = (_cameraRig != null && _cameraRig.Cam != null) ? _cameraRig.Cam.aspect : (16f / 9f);
            float fitH = (_height + 6.0f) * 0.5f;
            float fitW = (_width + 2.5f) * 0.5f / Mathf.Max(0.5f, aspect);
            _camOrthoSize = Mathf.Clamp(Mathf.Max(fitH, fitW), MinOrthoSize, GetMaxOrthoSize());
            _camPos = new Vector3((_width - 1) * 0.5f, (_height - 1) * 0.5f, -10f);
            _cameraRig?.SetEditorView(_camPos, _camOrthoSize);
        }

        private void ClampCameraPos()
        {
            float padX = 6f;
            float padY = 5f;
            _camPos.x = Mathf.Clamp(_camPos.x, -padX, Mathf.Max(0f, _width - 1) + padX);
            _camPos.y = Mathf.Clamp(_camPos.y, -padY, Mathf.Max(0f, _height - 1) + padY);
            _camPos.z = -10f;
        }

        private void BeginStroke()
        {
            _strokeUndoPushed = false;
            _strokeChangedAny = false;
        }

        private void EndStroke()
        {
            if (_strokeChangedAny)
            {
                MarkCurrentDirty();
                RecomputeStats();
                RefreshTopBar();
                RefreshStatusBar();
            }
            _strokeUndoPushed = false;
            _strokeChangedAny = false;
        }

        private void FinishActiveStroke()
        {
            if (_isDrawingLeft || _isErasingRight)
            {
                EndStroke();
            }
            _isDrawingLeft = false;
            _isErasingRight = false;
            _isPanning = false;
            _strokeUndoPushed = false;
            _strokeChangedAny = false;
        }

        private void PaintBresenham(Vector2Int a, Vector2Int b, char ch)
        {
            int x0 = a.x;
            int y0 = a.y;
            int x1 = b.x;
            int y1 = b.y;
            int dx = Mathf.Abs(x1 - x0);
            int dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            while (true)
            {
                if (y0 >= 0 && y0 < _height && x0 >= 0 && x0 < _width)
                    ApplyBrushAt(y0, x0, ch);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x0 += sx;
                }
                if (e2 <= dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        private void ApplyBrushAt(int r, int c, char ch)
        {
            if (r < 0 || r >= _height || c < 0 || c >= _width) return;

            bool removedDuplicate = false;
            if (ch == 'S' || ch == '@')
            {
                for (int rr = 0; rr < _height; rr++)
                {
                    for (int cc = 0; cc < _width; cc++)
                    {
                        if (_grid[rr, cc] == ch && (rr != r || cc != c))
                        {
                            if (!_strokeUndoPushed)
                            {
                                PushUndoSnapshot();
                                _strokeUndoPushed = true;
                            }
                            _grid[rr, cc] = '.';
                            UpdateTileRenderer(rr, cc);
                            if (rr + 1 < _height) UpdateTileRenderer(rr + 1, cc);
                            removedDuplicate = true;
                        }
                    }
                }
            }

            if (_grid[r, c] == ch)
            {
                if (removedDuplicate)
                {
                    _strokeChangedAny = true;
                    RecomputeStats();
                    RefreshStatusBar();
                }
                return;
            }

            if (!_strokeUndoPushed)
            {
                PushUndoSnapshot();
                _strokeUndoPushed = true;
            }

            _grid[r, c] = ch;
            _strokeChangedAny = true;
            UpdateTileRenderer(r, c);
            if (r + 1 < _height) UpdateTileRenderer(r + 1, c);
            RecomputeStats();
            RefreshStatusBar();
        }

        private void LoadCustomMapIntoEditor(CustomMapEntry entry, bool fitCamera)
        {
            FinishActiveStroke();
            if (entry == null)
            {
                LoadNewBlankDraft(fitCamera);
                return;
            }

            _currentMapId = string.IsNullOrEmpty(entry.Id) ? null : entry.Id;
            _mapName = CustomMapRepository.SanitizeName(entry.Name, CustomMapRepository.PeekNextDefaultName());
            _theme = CustomMapRepository.SanitizeTheme(entry.Theme);
            _isDirty = false;

            _undoStack.Clear();
            _redoStack.Clear();
            ResetConfirmTimers();

            ApplyRowsToGrid(CustomMapRepository.SanitizeRows(entry.Rows));
            RebuildGridVisuals();
            _parallax?.ApplyTheme(_theme);
            RecomputeStats();

            if (fitCamera) FitCameraToGrid();
            else ClampCameraPos();

            RefreshTopBar();
            RefreshStatusBar();
            UpdateCursorVisual();
        }

        private void LoadNewBlankDraft(bool fitCamera)
        {
            CustomMapEntry draft = CustomMapRepository.CreateBlankDraft(SectorTheme.PhosphorGreen);
            LoadCustomMapIntoEditor(draft, fitCamera);
        }

        private CustomMapEntry BuildCurrentEntry()
        {
            return new CustomMapEntry
            {
                Id = _currentMapId,
                Name = CustomMapRepository.SanitizeName(_mapName, CustomMapRepository.PeekNextDefaultName()),
                Theme = CustomMapRepository.SanitizeTheme(_theme),
                Rows = BuildGridRows()
            };
        }

        private string[] BuildGridRows()
        {
            string[] rows = new string[_height];
            char[] buf = new char[_width];
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                    buf[c] = _grid[r, c];
                rows[r] = new string(buf);
            }
            return rows;
        }

        private SectorDefinition BuildDraftDefinition()
        {
            return BuildCurrentEntry().ToSectorDefinition();
        }

        private void ApplyRowsToGrid(string[] rows)
        {
            int h = (rows != null && rows.Length > 0) ? rows.Length : MinHeight;
            int w = 1;
            if (rows != null)
            {
                for (int r = 0; r < rows.Length; r++)
                {
                    int len = rows[r] != null ? rows[r].Length : 0;
                    if (len > w) w = len;
                }
            }
            _height = Mathf.Clamp(h, MinHeight, MaxHeight);
            _width = Mathf.Clamp(w, MinWidth, MaxWidth);
            _grid = new char[_height, _width];

            for (int r = 0; r < _height; r++)
            {
                string row = (rows != null && r < rows.Length && rows[r] != null) ? rows[r] : string.Empty;
                for (int c = 0; c < _width; c++)
                {
                    char ch = c < row.Length ? row[c] : '.';
                    _grid[r, c] = CustomMapRepository.IsValidTileChar(ch) ? ch : '.';
                }
            }
        }

        private void SwitchCustomMap(int delta)
        {
            FinishActiveStroke();
            int count = CustomMapRepository.MapCount;
            if (count <= 0)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("暂无已保存地图 // 请先点击保存", RetroPalette.AmberAccent, 1.4f);
                return;
            }

            int currentIdx = CustomMapRepository.FindIndexById(_currentMapId);
            if (count == 1 && currentIdx == 0)
            {
                RetroAudioManager.Instance?.PlayUiClick();
                ShowToast("仅有一张已保存地图", RetroPalette.PhosphorMain, 1.0f);
                return;
            }

            if (_isDirty && (_switchConfirmTimer <= 0f || _pendingSwitchDelta != delta))
            {
                _switchConfirmTimer = 3.0f;
                _pendingSwitchDelta = delta;
                _newConfirmTimer = 0f;
                _delConfirmTimer = 0f;
                _impConfirmTimer = 0f;
                RetroAudioManager.Instance?.PlayUiClick();
                RefreshTopBar();
                ShowToast("有未保存修改! 再次点击</>切换或^S保存", RetroPalette.AmberBright, 2.8f);
                return;
            }

            int nextIdx;
            if (currentIdx < 0)
                nextIdx = delta >= 0 ? 0 : count - 1;
            else
                nextIdx = (currentIdx + delta + count) % count;

            CustomMapEntry next = CustomMapRepository.GetMap(nextIdx);
            RetroAudioManager.Instance?.PlayUiClick();
            LoadCustomMapIntoEditor(next, fitCamera: true);
            ShowToast($"已加载 {nextIdx + 1}/{count} {next.Name}", RetroPalette.PhosphorMain, 1.2f);
        }

        private void NewMapClicked()
        {
            FinishActiveStroke();
            if (_isDirty && _newConfirmTimer <= 0f)
            {
                _newConfirmTimer = 3.0f;
                _delConfirmTimer = 0f;
                _impConfirmTimer = 0f;
                _switchConfirmTimer = 0f;
                RetroAudioManager.Instance?.PlayUiClick();
                RefreshTopBar();
                ShowToast("有未保存修改! 再次点击新建或^S保存", RetroPalette.AmberBright, 2.8f);
                return;
            }

            ResetConfirmTimers();
            LoadNewBlankDraft(fitCamera: true);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast($"新建草稿 {_mapName}", RetroPalette.AmberBright, 1.4f);
        }

        private void CycleTheme()
        {
            PushUndoSnapshot();
            _theme = _theme switch
            {
                SectorTheme.PhosphorGreen => SectorTheme.AmberTerminal,
                SectorTheme.AmberTerminal => SectorTheme.CrimsonAlert,
                _ => SectorTheme.PhosphorGreen
            };
            MarkCurrentDirty();
            _parallax?.ApplyTheme(_theme);
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshTopBar();
            ShowToast($"主题 -> {GetThemeLabel(_theme)}", GetThemeColor(_theme), 1.0f);
        }

        private void ResizeGrid(int newW, int newH)
        {
            FinishActiveStroke();
            newW = Mathf.Clamp(newW, MinWidth, MaxWidth);
            newH = Mathf.Clamp(newH, MinHeight, MaxHeight);
            if (newW == _width && newH == _height)
            {
                ShowToast($"已达尺寸限制 ({MinWidth}-{MaxWidth} x {MinHeight}-{MaxHeight})", RetroPalette.AmberAccent, 1.1f);
                return;
            }

            PushUndoSnapshot();

            int oldW = _width;
            int oldH = _height;
            char[,] next = new char[newH, newW];
            for (int r = 0; r < newH; r++)
            {
                for (int c = 0; c < newW; c++)
                    next[r, c] = '.';
            }

            // Preserve bottom-left alignment so floor & spawn stay anchored while adding room above/right.
            for (int nr = 0; nr < newH; nr++)
            {
                int oldR = oldH - 1 - (newH - 1 - nr);
                if (oldR < 0 || oldR >= oldH) continue;
                for (int nc = 0; nc < newW && nc < oldW; nc++)
                {
                    next[nr, nc] = _grid[oldR, nc];
                }
            }

            // Maintain solid outer containment frame
            for (int c = 0; c < newW; c++)
            {
                next[0, c] = '#';
                next[newH - 1, c] = '#';
            }
            for (int r = 0; r < newH; r++)
            {
                next[r, 0] = '#';
                next[r, newW - 1] = '#';
            }

            _width = newW;
            _height = newH;
            _grid = next;
            MarkCurrentDirty();
            RebuildGridVisuals();
            RecomputeStats();
            ClampCameraPos();
            _cameraRig?.SetEditorView(_camPos, _camOrthoSize);
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshTopBar();
            RefreshStatusBar();
            if (_statSpawns == 0 && _statExits == 0)
                ShowToast($"已调整 {_width}x{_height} // 缺少 [S]出生点 与 [E]终点", RetroPalette.AmberBright, 2.4f);
            else if (_statSpawns == 0)
                ShowToast($"已调整 {_width}x{_height} // 缺少 [S]出生点", RetroPalette.AmberBright, 2.4f);
            else if (_statExits == 0)
                ShowToast($"已调整 {_width}x{_height} // 缺少 [E]终点", RetroPalette.AmberBright, 2.4f);
            else
                ShowToast($"尺寸已调整为 {_width}x{_height}", RetroPalette.PhosphorBright, 1.0f);
        }

        private void SealBorderWalls()
        {
            FinishActiveStroke();
            PushUndoSnapshot();
            for (int c = 0; c < _width; c++)
            {
                _grid[0, c] = '#';
                _grid[_height - 1, c] = '#';
            }
            for (int r = 0; r < _height; r++)
            {
                _grid[r, 0] = '#';
                _grid[r, _width - 1] = '#';
            }
            MarkCurrentDirty();
            RefreshAllTileRenderers();
            RecomputeStats();
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshTopBar();
            RefreshStatusBar();
            if (_statSpawns == 0 && _statExits == 0)
                ShowToast("边框已封边 // 请重新放置 [S] 与 [E]!", RetroPalette.AmberBright, 2.4f);
            else if (_statSpawns == 0)
                ShowToast("边框已封边 // 请重新放置 [S]出生点!", RetroPalette.AmberBright, 2.4f);
            else if (_statExits == 0)
                ShowToast("边框已封边 // 请重新放置 [E]终点!", RetroPalette.AmberBright, 2.4f);
            else
                ShowToast("已封住外圈边框墙", RetroPalette.PhosphorBright, 1.2f);
        }

        private void ClearInterior()
        {
            FinishActiveStroke();
            PushUndoSnapshot();
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                {
                    bool isBorder = (r == 0 || r == _height - 1 || c == 0 || c == _width - 1);
                    _grid[r, c] = isBorder ? '#' : '.';
                }
            }
            if (_height >= 4 && _width >= 8)
            {
                _grid[_height - 2, 2] = 'S';
                _grid[_height - 2, _width - 3] = 'E';
            }
            MarkCurrentDirty();
            RefreshAllTileRenderers();
            RecomputeStats();
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshTopBar();
            RefreshStatusBar();
            ShowToast("已清空内部 (保留边框、出生点、终点)", RetroPalette.AmberBright, 1.4f);
        }

        private void DeleteMapClicked()
        {
            FinishActiveStroke();
            if (_delConfirmTimer <= 0f)
            {
                _delConfirmTimer = 3.0f;
                _newConfirmTimer = 0f;
                _impConfirmTimer = 0f;
                _switchConfirmTimer = 0f;
                RetroAudioManager.Instance?.PlayUiClick();
                RefreshTopBar();
                ShowToast("再次点击删除以确认移除地图", RetroPalette.CrimsonHazard, 2.8f);
                return;
            }

            ResetConfirmTimers();
            if (!string.IsNullOrEmpty(_currentMapId))
            {
                int prevIdx = CustomMapRepository.FindIndexById(_currentMapId);
                string deletedName = _mapName;
                bool ok = CustomMapRepository.DeleteByIdAndSave(_currentMapId);
                if (!ok)
                {
                    RetroAudioManager.Instance?.PlayLocked();
                    RefreshTopBar();
                    ShowToast("删除失败! 请查看控制台", RetroPalette.CrimsonHazard, 2.4f);
                    return;
                }

                int remaining = CustomMapRepository.MapCount;
                if (remaining > 0)
                {
                    int targetIdx = Mathf.Clamp(prevIdx, 0, remaining - 1);
                    LoadCustomMapIntoEditor(CustomMapRepository.GetMap(targetIdx), fitCamera: true);
                }
                else
                {
                    LoadNewBlankDraft(fitCamera: true);
                }
                RetroAudioManager.Instance?.PlayUiClick();
                ShowToast($"已删除 {deletedName}", RetroPalette.AmberBright, 1.8f);
            }
            else
            {
                int remaining = CustomMapRepository.MapCount;
                if (remaining > 0)
                    LoadCustomMapIntoEditor(CustomMapRepository.GetMap(remaining - 1), fitCamera: true);
                else
                    LoadNewBlankDraft(fitCamera: true);
                RetroAudioManager.Instance?.PlayUiClick();
                ShowToast("草稿已丢弃", RetroPalette.AmberBright, 1.4f);
            }
        }

        private void CopyShareCode()
        {
            FinishActiveStroke();
            string code = MapShareCode.Encode(BuildCurrentEntry());
            bool copied = WebGLPlatformBridge.CopyToClipboard(code);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast(copied ? $"分享码已复制 ({code.Length}字符)" : "请在弹窗中复制分享码", copied ? RetroPalette.PhosphorBright : RetroPalette.AmberBright, 1.8f);
        }

        private void ImportShareCodeClicked()
        {
            FinishActiveStroke();
            if (!WebGLPlatformBridge.TryGetImportText("请粘贴地图分享码 (Ctrl+V):", out string clipboard, out bool cancelled))
            {
                if (cancelled)
                {
                    ShowToast("已取消导入", RetroPalette.AmberBright, 1.4f);
                    return;
                }
            }
            if (!MapShareCode.TryDecode(clipboard, out CustomMapEntry imported, out string error))
            {
                _impConfirmTimer = 0f;
                RefreshTopBar();
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast(error ?? "无效的分享码", RetroPalette.CrimsonHazard, 2.2f);
                return;
            }

            if (_isDirty && _impConfirmTimer <= 0f)
            {
                _impConfirmTimer = 3.0f;
                _newConfirmTimer = 0f;
                _delConfirmTimer = 0f;
                _switchConfirmTimer = 0f;
                RetroAudioManager.Instance?.PlayUiClick();
                RefreshTopBar();
                ShowToast("有未保存修改! 再次点击导入或先保存", RetroPalette.AmberBright, 2.8f);
                return;
            }

            ResetConfirmTimers();
            if (CustomMapRepository.UpsertAndSave(imported, out int savedIdx, out _))
            {
                CustomMapEntry saved = CustomMapRepository.GetMap(savedIdx);
                LoadCustomMapIntoEditor(saved, fitCamera: true);
                RetroAudioManager.Instance?.PlayCheckpoint();
                ShowToast($"已导入 {saved.Name} 并保存!", RetroPalette.PhosphorBright, 2.2f);
            }
            else
            {
                RetroAudioManager.Instance?.PlayLocked();
                RefreshTopBar();
                ShowToast("导入保存失败!", RetroPalette.CrimsonHazard, 2.4f);
            }
        }

        private void SaveCurrentMap()
        {
            FinishActiveStroke();
            CustomMapEntry entry = BuildCurrentEntry();
            if (CustomMapRepository.UpsertAndSave(entry, out int savedIdx, out _))
            {
                CustomMapEntry saved = CustomMapRepository.GetMap(savedIdx);
                if (saved != null)
                {
                    _currentMapId = saved.Id;
                    _mapName = saved.Name;
                }
                _isDirty = false;
                ResetConfirmTimers();
                RetroAudioManager.Instance?.PlayCheckpoint();
                RefreshTopBar();
                ShowToast($"已保存 {_mapName} ({savedIdx + 1}/{CustomMapRepository.MapCount})", RetroPalette.PhosphorBright, 2.2f);
            }
            else
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("保存失败! 请查看控制台", RetroPalette.CrimsonHazard, 2.5f);
            }
        }

        private void LaunchPlaytest()
        {
            FinishActiveStroke();
            if (_gameManager == null)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("未找到游戏管理器", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }
            RecomputeStats();
            if (_statSpawns != 1)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("需要且仅能有 1 个 [S]出生点", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }
            if (_statExits <= 0)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("至少需要 1 个 [E]终点门", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }
            if (_statBosses > 1)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("最多允许放置 1 个 [@]主机警卫", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }

            SectorDefinition draft = BuildDraftDefinition();
            _isInPlaytest = true;
            _isOpen = false;
            _hasHoverCell = false;
            _hoveredSlotIndex = -1;
            _toastTimer = 0f;
            if (_toastText != null) _toastText.gameObject.SetActive(false);
            if (_normalStatusGroup != null) _normalStatusGroup.SetActive(true);
            UpdateCursorVisual();

            if (_editorUiRoot != null) _editorUiRoot.SetActive(false);
            if (_editorWorldRoot != null) _editorWorldRoot.gameObject.SetActive(false);

            _gameManager.StartEditorPlaytest(draft);
        }

        private void TryExitToMenu()
        {
            FinishActiveStroke();
            if (_isDirty && _exitConfirmTimer <= 0f)
            {
                _exitConfirmTimer = 3.0f;
                RetroAudioManager.Instance?.PlayUiClick();
                ShowToast("有未保存修改! 再次按ESC/菜单退出或保存", RetroPalette.AmberBright, 2.8f);
                return;
            }

            ResetConfirmTimers();
            _isOpen = false;
            _isInPlaytest = false;
            _hasHoverCell = false;
            _hoveredSlotIndex = -1;
            UpdateCursorVisual();
            if (_editorWorldRoot != null) _editorWorldRoot.gameObject.SetActive(false);
            if (_editorUiRoot != null) _editorUiRoot.SetActive(false);
            LevelProgressManager.LaunchInEditorMode = false;
            _gameManager?.ReturnToMainMenu();
        }

        private void PushUndoSnapshot()
        {
            _undoStack.Add(CaptureSnapshot());
            if (_undoStack.Count > MaxUndoSteps)
                _undoStack.RemoveAt(0);
            _redoStack.Clear();
        }

        private void Undo()
        {
            FinishActiveStroke();
            if (_undoStack.Count == 0)
            {
                ShowToast("无可撤销操作", RetroPalette.AmberAccent, 0.9f);
                return;
            }
            _redoStack.Add(CaptureSnapshot());
            EditorSnapshot snap = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);
            RestoreSnapshot(snap);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast("已撤销", RetroPalette.PhosphorMain, 0.7f);
        }

        private void Redo()
        {
            FinishActiveStroke();
            if (_redoStack.Count == 0)
            {
                ShowToast("无可重做操作", RetroPalette.AmberAccent, 0.9f);
                return;
            }
            _undoStack.Add(CaptureSnapshot());
            EditorSnapshot snap = _redoStack[_redoStack.Count - 1];
            _redoStack.RemoveAt(_redoStack.Count - 1);
            RestoreSnapshot(snap);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast("已重做", RetroPalette.PhosphorMain, 0.7f);
        }

        private EditorSnapshot CaptureSnapshot()
        {
            char[] cells = new char[_width * _height];
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                    cells[r * _width + c] = _grid[r, c];
            }
            return new EditorSnapshot
            {
                Width = _width,
                Height = _height,
                Theme = _theme,
                Cells = cells
            };
        }

        private void RestoreSnapshot(EditorSnapshot snap)
        {
            bool sizeChanged = (snap.Width != _width || snap.Height != _height);
            _width = snap.Width;
            _height = snap.Height;
            _theme = snap.Theme;
            _grid = new char[_height, _width];
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                    _grid[r, c] = snap.Cells[r * _width + c];
            }
            MarkCurrentDirty();
            _parallax?.ApplyTheme(_theme);
            if (sizeChanged) RebuildGridVisuals();
            else RefreshAllTileRenderers();
            RecomputeStats();
            RefreshTopBar();
            RefreshStatusBar();
            UpdateCursorVisual();
        }

        private void MarkCurrentDirty()
        {
            _isDirty = true;
        }

        private void RecomputeStats()
        {
            _statSpawns = 0;
            _statExits = 0;
            _statStars = 0;
            _statBosses = 0;
            if (_grid == null) return;
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                {
                    switch (_grid[r, c])
                    {
                        case 'S': _statSpawns++; break;
                        case 'E': _statExits++; break;
                        case '*': _statStars++; break;
                        case '@': _statBosses++; break;
                    }
                }
            }
        }

        private void SelectPaletteSlot(int slotIndex)
        {
            if (_paletteSlots == null || slotIndex < 0 || slotIndex >= _paletteSlots.Length) return;
            if (_paletteSlots[slotIndex].IsRotateAction)
            {
                RotateActiveBrush();
                return;
            }

            _selectedSlotIndex = slotIndex;
            _activeBrush = _paletteSlots[slotIndex].CurrentChar;
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshPaletteSelection();
            UpdateCursorVisual();
            RefreshStatusBar();
        }

        private void SelectBrushChar(char ch, bool showMessage = false)
        {
            if (_paletteSlots == null) return;
            int slot = FindSlotForChar(ch);
            if (slot < 0)
            {
                slot = 0;
                ch = '.';
            }

            _selectedSlotIndex = slot;
            _activeBrush = ch;
            _paletteSlots[slot].CurrentChar = ch;
            UpdatePaletteSlotIcon(slot);
            RefreshPaletteSelection();
            UpdateCursorVisual();
            RefreshStatusBar();

            if (showMessage)
                ShowToast($"已吸取 [{ch}] {GetTileName(ch)}", RetroPalette.AmberBright, 1.0f);
        }

        private int FindSlotForChar(char ch)
        {
            if (_paletteSlots == null) return -1;
            for (int i = 0; i < _paletteSlots.Length; i++)
            {
                if (!_paletteSlots[i].IsRotateAction && _paletteSlots[i].CurrentChar == ch)
                    return i;
            }
            // Directional families share a single slot for spikes and turrets
            if (ch == '^' || ch == 'v' || ch == '<' || ch == '>') return 8;
            if (ch == 'L' || ch == 'R' || ch == 'U' || ch == 'N') return 13;
            return -1;
        }

        private void RotateActiveBrush()
        {
            char next = _activeBrush switch
            {
                '^' => '>',
                '>' => 'v',
                'v' => '<',
                '<' => '^',
                'L' => 'U',
                'U' => 'R',
                'R' => 'N',
                'N' => 'L',
                'Z' => 'z',
                'z' => 'H',
                'H' => 'h',
                'h' => 'Z',
                'M' => 'V',
                'V' => 'M',
                'O' => 'I',
                'I' => 'O',
                'G' => 'X',
                'X' => 'G',
                'P' => 'Q',
                'Q' => 'P',
                _ => _activeBrush
            };

            if (next == _activeBrush)
            {
                ShowToast($"[{_activeBrush}] {GetTileName(_activeBrush)} (不可旋转)", RetroPalette.PhosphorMain, 0.9f);
                return;
            }

            SelectBrushChar(next, showMessage: false);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast($"画刷 -> [{next}] {GetTileName(next)}", RetroPalette.AmberBright, 0.95f);
        }

        // --- WORLD VISUALS ---

        private void EnsureWorldVisualsBuilt()
        {
            if (_editorWorldRoot != null) return;

            _editorWorldRoot = new GameObject("LevelEditorWorld").transform;
            _tilesRoot = new GameObject("Tiles").transform;
            _tilesRoot.SetParent(_editorWorldRoot, false);
            _gridLinesRoot = new GameObject("GridLines").transform;
            _gridLinesRoot.SetParent(_editorWorldRoot, false);
            _borderRoot = new GameObject("BorderLines").transform;
            _borderRoot.SetParent(_editorWorldRoot, false);

            _borderLines = new SpriteRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject go = new GameObject($"Border_{i}");
                go.transform.SetParent(_borderRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _whiteSquare;
                sr.color = RetroPalette.PhosphorMain;
                sr.sortingOrder = 18;
                _borderLines[i] = sr;
            }

            GameObject ghostGo = new GameObject("CursorGhost");
            ghostGo.transform.SetParent(_editorWorldRoot, false);
            _cursorGhost = ghostGo.AddComponent<SpriteRenderer>();
            _cursorGhost.sortingOrder = 24;
            ghostGo.SetActive(false);

            _cursorBoxLines = new SpriteRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject go = new GameObject($"CursorLine_{i}");
                go.transform.SetParent(_editorWorldRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _whiteSquare;
                sr.color = RetroPalette.AmberBright;
                sr.sortingOrder = 25;
                _cursorBoxLines[i] = sr;
                go.SetActive(false);
            }
        }

        private void RebuildGridVisuals()
        {
            EnsureWorldVisualsBuilt();

            // Clear old tile renderers
            for (int i = _tilesRoot.childCount - 1; i >= 0; i--)
                Destroy(_tilesRoot.GetChild(i).gameObject);

            _tileRenderers = new SpriteRenderer[_height, _width];
            for (int r = 0; r < _height; r++)
            {
                int worldY = _height - 1 - r;
                for (int c = 0; c < _width; c++)
                {
                    GameObject go = new GameObject($"E_{c}_{r}");
                    go.transform.SetParent(_tilesRoot, false);
                    go.transform.localPosition = new Vector3(c, worldY, 0f);
                    SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = 5;
                    sr.enabled = false;
                    _tileRenderers[r, c] = sr;
                }
            }

            RefreshAllTileRenderers();
            RebuildGridLines();
        }

        private void RebuildGridLines()
        {
            int needed = (_width + 1) + (_height + 1);
            while (_gridLinePool.Count < needed)
            {
                GameObject go = new GameObject($"GL_{_gridLinePool.Count}");
                go.transform.SetParent(_gridLinesRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _whiteSquare;
                sr.sortingOrder = -20;
                _gridLinePool.Add(sr);
            }

            Color minorCol = RetroPalette.WithAlpha(RetroPalette.PhosphorDark, 0.28f);
            Color majorCol = RetroPalette.WithAlpha(RetroPalette.PhosphorDark, 0.56f);
            int idx = 0;
            float centerY = (_height - 1) * 0.5f;
            float centerX = (_width - 1) * 0.5f;

            for (int c = 0; c <= _width; c++)
            {
                SpriteRenderer sr = _gridLinePool[idx++];
                sr.gameObject.SetActive(true);
                bool major = (c % 5 == 0);
                sr.color = major ? majorCol : minorCol;
                sr.transform.localPosition = new Vector3(c - 0.5f, centerY, 0f);
                sr.transform.localScale = new Vector3(major ? 0.045f : 0.025f, _height, 1f);
            }

            for (int r = 0; r <= _height; r++)
            {
                SpriteRenderer sr = _gridLinePool[idx++];
                sr.gameObject.SetActive(true);
                bool major = (r % 5 == 0);
                sr.color = major ? majorCol : minorCol;
                sr.transform.localPosition = new Vector3(centerX, r - 0.5f, 0f);
                sr.transform.localScale = new Vector3(_width, major ? 0.045f : 0.025f, 1f);
            }

            for (int i = idx; i < _gridLinePool.Count; i++)
                _gridLinePool[i].gameObject.SetActive(false);

            // Outer glowing phosphor border frame
            const float bt = 0.09f;
            float left = -0.5f;
            float right = _width - 0.5f;
            float bottom = -0.5f;
            float top = _height - 0.5f;
            SetLine(_borderLines[0], new Vector3(centerX, top, 0f), new Vector3(_width + bt, bt, 1f));
            SetLine(_borderLines[1], new Vector3(centerX, bottom, 0f), new Vector3(_width + bt, bt, 1f));
            SetLine(_borderLines[2], new Vector3(left, centerY, 0f), new Vector3(bt, _height + bt, 1f));
            SetLine(_borderLines[3], new Vector3(right, centerY, 0f), new Vector3(bt, _height + bt, 1f));
        }

        private void RefreshAllTileRenderers()
        {
            if (_tileRenderers == null) return;
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                    UpdateTileRenderer(r, c);
            }
        }

        private void UpdateTileRenderer(int r, int c)
        {
            if (_tileRenderers == null || r < 0 || r >= _height || c < 0 || c >= _width) return;
            SpriteRenderer sr = _tileRenderers[r, c];
            if (sr == null) return;

            char ch = _grid[r, c];
            if (ch == '.' || _sectorBuilder == null)
            {
                sr.enabled = false;
                return;
            }

            if (ch == '#')
            {
                bool hasAbove = (r > 0 && _grid[r - 1, c] == '#');
                sr.sprite = _sectorBuilder.GetSolidSpriteForCell(c, r, hasAbove);
                sr.color = Color.white;
                sr.transform.localRotation = Quaternion.identity;
                sr.enabled = sr.sprite != null;
                return;
            }

            if (_sectorBuilder.TryGetTileVisual(ch, out Sprite sprite, out Color tint, out float rotDeg))
            {
                sr.sprite = sprite;
                sr.color = tint;
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
                sr.enabled = true;
            }
            else
            {
                sr.enabled = false;
            }
        }

        private void UpdateCursorVisual()
        {
            if (_cursorGhost == null || _cursorBoxLines == null) return;

            bool show = _isOpen && !_isInPlaytest && _hasHoverCell;
            if (!show)
            {
                _cursorGhost.gameObject.SetActive(false);
                for (int i = 0; i < 4; i++) _cursorBoxLines[i].gameObject.SetActive(false);
                return;
            }

            Vector3 pos = new Vector3(_hoverCell.x, _height - 1 - _hoverCell.y, 0f);
            Color boxCol = _activeBrush == '.' ? RetroPalette.CrimsonHazard : RetroPalette.AmberBright;
            const float ct = 0.08f;
            SetLine(_cursorBoxLines[0], pos + new Vector3(0f, 0.5f, 0f), new Vector3(1.0f + ct, ct, 1f), boxCol);
            SetLine(_cursorBoxLines[1], pos + new Vector3(0f, -0.5f, 0f), new Vector3(1.0f + ct, ct, 1f), boxCol);
            SetLine(_cursorBoxLines[2], pos + new Vector3(-0.5f, 0f, 0f), new Vector3(ct, 1.0f + ct, 1f), boxCol);
            SetLine(_cursorBoxLines[3], pos + new Vector3(0.5f, 0f, 0f), new Vector3(ct, 1.0f + ct, 1f), boxCol);
            for (int i = 0; i < 4; i++) _cursorBoxLines[i].gameObject.SetActive(true);

            if (_activeBrush == '.')
            {
                _cursorGhost.sprite = _whiteSquare;
                _cursorGhost.color = RetroPalette.WithAlpha(RetroPalette.CrimsonHazard, 0.24f);
                _cursorGhost.transform.localPosition = pos;
                _cursorGhost.transform.localRotation = Quaternion.identity;
                _cursorGhost.transform.localScale = Vector3.one * 0.92f;
                _cursorGhost.gameObject.SetActive(true);
            }
            else if (_sectorBuilder != null && _sectorBuilder.TryGetTileVisual(_activeBrush, out Sprite sp, out Color tint, out float rot))
            {
                _cursorGhost.sprite = sp;
                _cursorGhost.color = RetroPalette.WithAlpha(tint, 0.55f);
                _cursorGhost.transform.localPosition = pos;
                _cursorGhost.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
                _cursorGhost.transform.localScale = Vector3.one;
                _cursorGhost.gameObject.SetActive(true);
            }
            else
            {
                _cursorGhost.gameObject.SetActive(false);
            }
        }

        private static void SetLine(SpriteRenderer sr, Vector3 pos, Vector3 scale, Color? colorOverride = null)
        {
            sr.transform.localPosition = pos;
            sr.transform.localScale = scale;
            if (colorOverride.HasValue) sr.color = colorOverride.Value;
        }

        // --- PROCEDURAL UI (768x432 CRT Canvas, native 8x8 DOS font) ---

        private void EnsureUiBuilt()
        {
            if (_uiBuilt || _editorUiRoot == null) return;

            Transform root = _editorUiRoot.transform;

            // TOP TOOLBAR (712 x 46)
            GameObject topBar = CreateUi("TopToolbar", root);
            _topBarRt = topBar.GetComponent<RectTransform>();
            _topBarRt.anchorMin = new Vector2(0.5f, 1f);
            _topBarRt.anchorMax = new Vector2(0.5f, 1f);
            _topBarRt.pivot = new Vector2(0.5f, 1f);
            _topBarRt.anchoredPosition = new Vector2(0f, -6f);
            _topBarRt.sizeDelta = new Vector2(712f, 46f);
            Image topBg = topBar.AddComponent<Image>();
            topBg.sprite = _whiteSquare;
            topBg.color = RetroPalette.PanelBackdrop;
            topBg.raycastTarget = true;
            AddHorizontalLine(topBar.transform, "TopBottomRule", 0f, RetroPalette.PhosphorMain);

            // Row 1 (y=-3, height=20)
            CreateButton(topBar.transform, "PrevMap", "<", 6f, -3f, 24f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, () => SwitchCustomMap(-1), out _, out _);

            GameObject titleBox = CreateUi("MapTitleBox", topBar.transform);
            SetTopLeft(titleBox.GetComponent<RectTransform>(), 34f, -3f, 240f, 20f);
            Image titleBorder = titleBox.AddComponent<Image>();
            titleBorder.sprite = _whiteSquare;
            titleBorder.color = RetroPalette.PhosphorDark;
            titleBorder.raycastTarget = false;
            GameObject titleFill = CreateUi("Fill", titleBox.transform);
            StretchInset(titleFill.GetComponent<RectTransform>(), 1f);
            Image titleFillImg = titleFill.AddComponent<Image>();
            titleFillImg.sprite = _whiteSquare;
            titleFillImg.color = RetroPalette.ScreenBg;
            titleFillImg.raycastTarget = false;
            _mapTitleText = CreateText("MapTitle", titleFill.transform, "新建 自定义_01", 12, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            StretchInset(_mapTitleText.rectTransform, 0f);

            CreateButton(topBar.transform, "NextMap", ">", 278f, -3f, 24f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, () => SwitchCustomMap(1), out _, out _);

            CreateButton(topBar.transform, "NewBtn", "新建", 308f, -3f, 48f, 20f,
                RetroPalette.AmberAccent, RetroPalette.AmberBright, NewMapClicked, out _newBtnBorder, out _newBtnText);

            CreateButton(topBar.transform, "ThemeBtn", "主题:绿幕", 362f, -3f, 76f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, CycleTheme, out _, out _themeBtnText);

            CreateButton(topBar.transform, "SaveBtn", "保存", 444f, -3f, 78f, 20f,
                RetroPalette.PhosphorMain, RetroPalette.PhosphorBright, SaveCurrentMap, out _saveBtnBorder, out _saveBtnText);

            CreateButton(topBar.transform, "PlayBtn", "游玩", 528f, -3f, 88f, 20f,
                RetroPalette.AmberAccent, RetroPalette.AmberBright, LaunchPlaytest, out _, out _);

            CreateButton(topBar.transform, "MenuBtn", "菜单", 622f, -3f, 84f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.AmberAccent, TryExitToMenu, out _, out _);

            // Row 2 (y=-25, height=18)
            CreateButton(topBar.transform, "WMinus", "宽-", 12f, -25f, 26f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width - 2, _height), out _, out _);
            _widthText = CreateReadoutChip(topBar.transform, "WidthVal", 40f, -25f, 50f, 18f, "宽:48");
            CreateButton(topBar.transform, "WPlus", "宽+", 92f, -25f, 26f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width + 2, _height), out _, out _);

            CreateButton(topBar.transform, "HMinus", "高-", 128f, -25f, 26f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width, _height - 1), out _, out _);
            _heightText = CreateReadoutChip(topBar.transform, "HeightVal", 156f, -25f, 50f, 18f, "高:16");
            CreateButton(topBar.transform, "HPlus", "高+", 208f, -25f, 26f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width, _height + 1), out _, out _);

            CreateButton(topBar.transform, "UndoBtn", "撤销", 246f, -25f, 54f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, Undo, out _, out _undoBtnText);
            CreateButton(topBar.transform, "RedoBtn", "重做", 306f, -25f, 54f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, Redo, out _, out _redoBtnText);

            CreateButton(topBar.transform, "BdrBtn", "封边", 372f, -25f, 50f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, SealBorderWalls, out _, out _);
            CreateButton(topBar.transform, "ClrBtn", "清空", 428f, -25f, 50f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.AmberAccent, ClearInterior, out _, out _);
            CreateButton(topBar.transform, "DelBtn", "删除", 484f, -25f, 56f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.CrimsonHazard, DeleteMapClicked, out _delBtnBorder, out _delBtnText);

            CreateButton(topBar.transform, "ShareBtn", "分享码", 552f, -25f, 72f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, CopyShareCode, out _, out _);
            CreateButton(topBar.transform, "ImpBtn", "导入", 630f, -25f, 70f, 18f,
                RetroPalette.AmberAccent, RetroPalette.AmberBright, ImportShareCodeClicked, out _impBtnBorder, out _impBtnText);

            // BOTTOM PALETTE & STATUS BAR (712 x 54)
            GameObject bottomBar = CreateUi("BottomPaletteBar", root);
            _bottomBarRt = bottomBar.GetComponent<RectTransform>();
            _bottomBarRt.anchorMin = new Vector2(0.5f, 0f);
            _bottomBarRt.anchorMax = new Vector2(0.5f, 0f);
            _bottomBarRt.pivot = new Vector2(0.5f, 0f);
            _bottomBarRt.anchoredPosition = new Vector2(0f, 6f);
            _bottomBarRt.sizeDelta = new Vector2(712f, 54f);
            Image bottomBg = bottomBar.AddComponent<Image>();
            bottomBg.sprite = _whiteSquare;
            bottomBg.color = RetroPalette.PanelBackdrop;
            bottomBg.raycastTarget = true;
            AddHorizontalLine(bottomBar.transform, "BottomTopRule", 1f, RetroPalette.PhosphorMain);

            // Status strip (top 18px)
            _normalStatusGroup = CreateUi("NormalStatusGroup", bottomBar.transform);
            RectTransform nsRt = _normalStatusGroup.GetComponent<RectTransform>();
            nsRt.anchorMin = new Vector2(0f, 1f);
            nsRt.anchorMax = new Vector2(1f, 1f);
            nsRt.pivot = new Vector2(0.5f, 1f);
            nsRt.anchoredPosition = new Vector2(0f, -1f);
            nsRt.sizeDelta = new Vector2(0f, 17f);

            _brushStatusText = CreateText("BrushStatus", _normalStatusGroup.transform, "[#] 实心砖", 12, RetroPalette.AmberBright, TextAnchor.MiddleLeft);
            _brushStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _brushStatusText.rectTransform.anchorMax = new Vector2(0.38f, 1f);
            _brushStatusText.rectTransform.offsetMin = new Vector2(8f, 0f);
            _brushStatusText.rectTransform.offsetMax = Vector2.zero;

            _coordStatusText = CreateText("CoordStatus", _normalStatusGroup.transform, "(X:-- Y:--)", 12, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            _coordStatusText.rectTransform.anchorMin = new Vector2(0.38f, 0f);
            _coordStatusText.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            _coordStatusText.rectTransform.offsetMin = Vector2.zero;
            _coordStatusText.rectTransform.offsetMax = Vector2.zero;

            _statsStatusText = CreateText("StatsStatus", _normalStatusGroup.transform, "起:1 终:1 星:0 R:旋转 TAB:游玩", 12, RetroPalette.PhosphorBright, TextAnchor.MiddleRight);
            _statsStatusText.rectTransform.anchorMin = new Vector2(0.55f, 0f);
            _statsStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _statsStatusText.rectTransform.offsetMin = Vector2.zero;
            _statsStatusText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            _toastText = CreateText("ToastText", bottomBar.transform, "", 12, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
            RectTransform ttRt = _toastText.rectTransform;
            ttRt.anchorMin = new Vector2(0f, 1f);
            ttRt.anchorMax = new Vector2(1f, 1f);
            ttRt.pivot = new Vector2(0.5f, 1f);
            ttRt.anchoredPosition = new Vector2(0f, -1f);
            ttRt.sizeDelta = new Vector2(-12f, 17f);
            _toastText.gameObject.SetActive(false);

            // Palette strip (26 slots x 27px + 25 = 706px inside 712px)
            _paletteSlots = new PaletteSlotUI[PaletteEntries.Length];
            float slotStartX = 6f;
            const float slotStep = 27f;
            const float slotSize = 25f;

            for (int i = 0; i < PaletteEntries.Length; i++)
            {
                int slotIdx = i;
                PaletteEntry entry = PaletteEntries[i];

                GameObject slotGo = CreateUi($"Slot_{i}", bottomBar.transform);
                RectTransform sRt = slotGo.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0f);
                sRt.anchorMax = new Vector2(0f, 0f);
                sRt.pivot = new Vector2(0f, 0f);
                sRt.anchoredPosition = new Vector2(slotStartX + i * slotStep, 5f);
                sRt.sizeDelta = new Vector2(slotSize, slotSize);

                Image borderImg = slotGo.AddComponent<Image>();
                borderImg.sprite = _whiteSquare;
                borderImg.color = RetroPalette.PhosphorDark;
                borderImg.raycastTarget = false;

                GameObject innerGo = CreateUi("Inner", slotGo.transform);
                StretchInset(innerGo.GetComponent<RectTransform>(), 2f);
                Image bgImg = innerGo.AddComponent<Image>();
                bgImg.sprite = _whiteSquare;
                bgImg.color = RetroPalette.BgCodeDim;
                bgImg.raycastTarget = true;

                Button btn = innerGo.AddComponent<Button>();
                btn.targetGraphic = bgImg;
                Navigation nav = btn.navigation;
                nav.mode = Navigation.Mode.None;
                btn.navigation = nav;
                btn.onClick.AddListener(() => SelectPaletteSlot(slotIdx));

                PaletteSlotHover hover = innerGo.AddComponent<PaletteSlotHover>();
                hover.Init(
                    () =>
                    {
                        _hoveredSlotIndex = slotIdx;
                        RefreshStatusBar();
                    },
                    () =>
                    {
                        if (_hoveredSlotIndex == slotIdx)
                        {
                            _hoveredSlotIndex = -1;
                            RefreshStatusBar();
                        }
                    });

                PaletteSlotUI ui = new PaletteSlotUI
                {
                    Root = sRt,
                    Border = borderImg,
                    Bg = bgImg,
                    CurrentChar = entry.DefaultChar,
                    IsRotateAction = entry.IsRotateAction
                };

                if (entry.IsRotateAction)
                {
                    Text rotTxt = CreateText("RotLbl", innerGo.transform, "转", 12, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
                    StretchInset(rotTxt.rectTransform, 0f);
                    ui.ActionText = rotTxt;
                }
                else if (entry.DefaultChar == '.')
                {
                    GameObject cross = CreateUi("EraseX", innerGo.transform);
                    StretchInset(cross.GetComponent<RectTransform>(), 0f);
                    GameObject barA = CreateUi("BarA", cross.transform);
                    RectTransform aRt = barA.GetComponent<RectTransform>();
                    aRt.anchorMin = aRt.anchorMax = new Vector2(0.5f, 0.5f);
                    aRt.sizeDelta = new Vector2(14f, 2f);
                    aRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    Image aImg = barA.AddComponent<Image>();
                    aImg.sprite = _whiteSquare;
                    aImg.color = RetroPalette.CrimsonHazard;
                    aImg.raycastTarget = false;

                    GameObject barB = CreateUi("BarB", cross.transform);
                    RectTransform bRt = barB.GetComponent<RectTransform>();
                    bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.sizeDelta = new Vector2(14f, 2f);
                    bRt.localRotation = Quaternion.Euler(0f, 0f, -45f);
                    Image bImg = barB.AddComponent<Image>();
                    bImg.sprite = _whiteSquare;
                    bImg.color = RetroPalette.CrimsonHazard;
                    bImg.raycastTarget = false;

                    ui.EraseCross = cross;
                }
                else
                {
                    GameObject iconGo = CreateUi("Icon", innerGo.transform);
                    RectTransform iRt = iconGo.GetComponent<RectTransform>();
                    iRt.anchorMin = iRt.anchorMax = new Vector2(0.5f, 0.5f);
                    iRt.sizeDelta = new Vector2(18f, 18f);
                    Image iconImg = iconGo.AddComponent<Image>();
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;
                    ui.Icon = iconImg;
                }

                _paletteSlots[i] = ui;
                UpdatePaletteSlotIcon(i);
            }

            SetLayerRecursive(_editorUiRoot, 5);
            _uiBuilt = true;
            RefreshPaletteSelection();
            RefreshTopBar();
            RefreshStatusBar();
        }

        private void UpdatePaletteSlotIcon(int slotIdx)
        {
            if (_paletteSlots == null || slotIdx < 0 || slotIdx >= _paletteSlots.Length) return;
            PaletteSlotUI ui = _paletteSlots[slotIdx];
            if (ui.Icon == null || _sectorBuilder == null) return;

            if (_sectorBuilder.TryGetTileVisual(ui.CurrentChar, out Sprite sp, out Color tint, out float rotDeg))
            {
                ui.Icon.sprite = sp;
                ui.Icon.color = tint;
                ui.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
                ui.Icon.enabled = true;
            }
            else
            {
                ui.Icon.enabled = false;
            }
        }

        private void RefreshPaletteSelection()
        {
            if (_paletteSlots == null) return;
            for (int i = 0; i < _paletteSlots.Length; i++)
            {
                PaletteSlotUI ui = _paletteSlots[i];
                bool selected = (!ui.IsRotateAction && i == _selectedSlotIndex);
                if (ui.Border != null)
                {
                    ui.Border.color = selected
                        ? RetroPalette.AmberBright
                        : (ui.IsRotateAction ? RetroPalette.AmberAccent : RetroPalette.PhosphorDark);
                }
                if (ui.Bg != null)
                {
                    ui.Bg.color = selected
                        ? RetroPalette.BgAmberDim
                        : RetroPalette.BgCodeDim;
                }
            }
        }

        private void RefreshTopBar()
        {
            if (!_uiBuilt) return;

            int savedIdx = CustomMapRepository.FindIndexById(_currentMapId);
            int total = CustomMapRepository.MapCount;
            string dirtyMark = _isDirty ? "*" : "";
            if (_mapTitleText != null)
            {
                if (savedIdx >= 0 && total > 0)
                    _mapTitleText.text = $"{savedIdx + 1}/{total} {_mapName}{dirtyMark}";
                else
                    _mapTitleText.text = $"新建 {_mapName}{dirtyMark}";
                _mapTitleText.color = _isDirty ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;
            }

            if (_newBtnText != null)
                _newBtnText.text = _newConfirmTimer > 0f ? "新建?" : "新建";
            if (_newBtnBorder != null)
                _newBtnBorder.color = _newConfirmTimer > 0f ? RetroPalette.CrimsonHazard : RetroPalette.AmberAccent;

            if (_themeBtnText != null)
            {
                _themeBtnText.text = $"主题:{GetThemeLabel(_theme)}";
                _themeBtnText.color = GetThemeColor(_theme);
            }

            if (_saveBtnBorder != null)
                _saveBtnBorder.color = _isDirty ? RetroPalette.AmberBright : RetroPalette.PhosphorMain;
            if (_saveBtnText != null)
                _saveBtnText.color = _isDirty ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;

            if (_widthText != null) _widthText.text = $"宽:{_width}";
            if (_heightText != null) _heightText.text = $"高:{_height}";

            if (_undoBtnText != null)
                _undoBtnText.color = _undoStack.Count > 0 ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark;
            if (_redoBtnText != null)
                _redoBtnText.color = _redoStack.Count > 0 ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark;

            if (_delBtnText != null)
                _delBtnText.text = _delConfirmTimer > 0f ? "删除?" : "删除";
            if (_delBtnBorder != null)
                _delBtnBorder.color = _delConfirmTimer > 0f ? RetroPalette.CrimsonHazard : RetroPalette.PhosphorDark;

            if (_impBtnText != null)
                _impBtnText.text = _impConfirmTimer > 0f ? "导入?" : "导入";
            if (_impBtnBorder != null)
                _impBtnBorder.color = _impConfirmTimer > 0f ? RetroPalette.CrimsonHazard : RetroPalette.AmberAccent;
        }

        private void RefreshStatusBar()
        {
            if (!_uiBuilt) return;

            if (_brushStatusText != null)
            {
                if (_hoveredSlotIndex >= 0 && _hoveredSlotIndex < _paletteSlots.Length)
                {
                    PaletteSlotUI hovered = _paletteSlots[_hoveredSlotIndex];
                    if (hovered.IsRotateAction)
                        _brushStatusText.text = "[R] 旋转画刷";
                    else
                        _brushStatusText.text = $"[{hovered.CurrentChar}] {GetTileName(hovered.CurrentChar)}";
                }
                else
                {
                    _brushStatusText.text = $"[{_activeBrush}] {GetTileName(_activeBrush)}";
                }
            }

            if (_coordStatusText != null)
            {
                _coordStatusText.text = _hasHoverCell
                    ? $"(X:{_hoverCell.x:00} Y:{_hoverCell.y:00})"
                    : "(X:-- Y:--)";
            }

            if (_statsStatusText != null)
            {
                bool spawnOk = _statSpawns == 1;
                bool exitOk = _statExits >= 1;
                _statsStatusText.text = $"起:{_statSpawns} 终:{_statExits} 星:{_statStars} R:旋转 TAB:游玩";
                _statsStatusText.color = (spawnOk && exitOk) ? RetroPalette.PhosphorMain : RetroPalette.AmberAccent;
            }
        }

        private void ShowToast(string msg, Color color, float duration)
        {
            if (!_uiBuilt || _toastText == null || _normalStatusGroup == null) return;
            _toastText.text = msg;
            _toastText.color = color;
            _toastText.gameObject.SetActive(true);
            _normalStatusGroup.SetActive(false);
            _toastTimer = Mathf.Max(0.4f, duration);
        }

        // --- UI HELPERS ---

        private GameObject CreateUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private void AddHorizontalLine(Transform parent, string name, float anchorY, Color color)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, anchorY);
            rt.anchorMax = new Vector2(1f, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.sizeDelta = new Vector2(0f, 1f);
            Image img = go.AddComponent<Image>();
            img.sprite = _whiteSquare;
            img.color = color;
            img.raycastTarget = false;
        }

        private Text CreateText(string name, Transform parent, string text, int fontSize, Color color, TextAnchor align)
        {
            GameObject go = CreateUi(name, parent);
            Text t = go.AddComponent<Text>();
            t.font = _dosFont;
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private Text CreateReadoutChip(Transform parent, string name, float x, float y, float w, float h, string initial)
        {
            GameObject box = CreateUi(name + "_Box", parent);
            SetTopLeft(box.GetComponent<RectTransform>(), x, y, w, h);
            Image bImg = box.AddComponent<Image>();
            bImg.sprite = _whiteSquare;
            bImg.color = RetroPalette.ScreenBg;
            bImg.raycastTarget = false;
            Text t = CreateText(name, box.transform, initial, 12, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            StretchInset(t.rectTransform, 0f);
            return t;
        }

        private void CreateButton(
            Transform parent,
            string name,
            string label,
            float x,
            float y,
            float w,
            float h,
            Color borderColor,
            Color textColor,
            Action onClick,
            out Image borderImg,
            out Text labelText)
        {
            GameObject borderGo = CreateUi(name + "_Border", parent);
            SetTopLeft(borderGo.GetComponent<RectTransform>(), x, y, w, h);
            borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = _whiteSquare;
            borderImg.color = borderColor;
            borderImg.raycastTarget = false;

            GameObject go = CreateUi(name, borderGo.transform);
            StretchInset(go.GetComponent<RectTransform>(), 1f);
            Image bg = go.AddComponent<Image>();
            bg.sprite = _whiteSquare;
            bg.color = Color.white;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            ColorBlock cb = btn.colors;
            cb.normalColor = RetroPalette.BgCodeDim;
            cb.highlightedColor = RetroPalette.PhosphorDark;
            cb.selectedColor = RetroPalette.PhosphorDark;
            cb.pressedColor = RetroPalette.PhosphorMain;
            cb.fadeDuration = 0.05f;
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());

            labelText = CreateText("Label", go.transform, label, 12, textColor, TextAnchor.MiddleCenter);
            StretchInset(labelText.rectTransform, 0f);
        }

        private static void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void StretchInset(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static string GetThemeLabel(SectorTheme theme)
        {
            return theme switch
            {
                SectorTheme.AmberTerminal => "琥珀",
                SectorTheme.CrimsonAlert => "警报",
                _ => "绿幕"
            };
        }

        private static Color GetThemeColor(SectorTheme theme)
        {
            return theme switch
            {
                SectorTheme.AmberTerminal => RetroPalette.AmberBright,
                SectorTheme.CrimsonAlert => RetroPalette.CrimsonHazard,
                _ => RetroPalette.PhosphorBright
            };
        }

        private static string GetTileName(char ch)
        {
            return ch switch
            {
                '.' => "橡皮擦",
                '#' => "实心砖",
                '-' => "单向板",
                'M' => "水平移动台",
                'V' => "垂直升降台",
                'C' => "碎裂平台",
                'B' => "弹跳垫",
                'D' => "冲刺晶核",
                '^' => "尖刺↑",
                'v' => "尖刺↓",
                '<' => "尖刺←",
                '>' => "尖刺→",
                'Z' => "竖激光A",
                'z' => "竖激光B",
                'H' => "横激光A",
                'h' => "横激光B",
                'L' => "左炮塔",
                'R' => "右炮塔",
                'U' => "上炮塔",
                'N' => "下炮塔",
                'O' => "横电锯",
                'I' => "竖电锯",
                'G' => "闸门0",
                'X' => "闸门1",
                'P' => "开关0",
                'Q' => "开关1",
                '*' => "星星",
                'S' => "出生点",
                '@' => "主机警卫",
                'K' => "检查点",
                'E' => "终点门",
                _ => "未知"
            };
        }
    }
}
