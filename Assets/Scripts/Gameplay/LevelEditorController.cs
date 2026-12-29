using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Phosphor94
{
    /// <summary>
    /// In-game retro CRT tilemap editor for editing, playtesting, and saving the 8 official sectors.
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

        private const int MinWidth = 24;
        private const int MaxWidth = 192;
        private const int MinHeight = 14;
        private const int MaxHeight = 56;
        private const int MaxUndoSteps = 50;
        private const float MinOrthoSize = 4.5f;
        private const string EditorKeyHintText = "LMB:DRAW RMB:ERASE WASD/MMB:PAN\nWHEEL:ZOOM R:ROT TAB:TEST ^S:SAVE";

        private static readonly PaletteEntry[] PaletteEntries =
        {
            new PaletteEntry('.', "ERASE"),
            new PaletteEntry('#', "SOLID"),
            new PaletteEntry('-', "ONE-WAY"),
            new PaletteEntry('M', "MOVE-H"),
            new PaletteEntry('V', "MOVE-V"),
            new PaletteEntry('C', "CRUMBLE"),
            new PaletteEntry('B', "BOUNCE"),
            new PaletteEntry('D', "DASH NODE"),
            new PaletteEntry('^', "SPIKE"),
            new PaletteEntry('Z', "LASER V-A"),
            new PaletteEntry('z', "LASER V-B"),
            new PaletteEntry('H', "LASER H-A"),
            new PaletteEntry('h', "LASER H-B"),
            new PaletteEntry('L', "TURRET"),
            new PaletteEntry('O', "SAW-H"),
            new PaletteEntry('I', "SAW-V"),
            new PaletteEntry('G', "DOOR CH0"),
            new PaletteEntry('X', "DOOR CH1"),
            new PaletteEntry('P', "SW CH0"),
            new PaletteEntry('Q', "SW CH1"),
            new PaletteEntry('*', "STAR"),
            new PaletteEntry('S', "SPAWN"),
            new PaletteEntry('K', "CHECKPT"),
            new PaletteEntry('E', "EXIT"),
            new PaletteEntry('@', "BOSS"),
            new PaletteEntry(' ', "ROTATE", isRotateAction: true)
        };

        private bool _isOpen;
        private bool _isInPlaytest;
        private bool _uiBuilt;
        private int _sectorIndex;
        private string _codeName = "01_BOOT_SECTOR";
        private string _displayTitle = "SECTOR 01 // BOOT_SECTOR";
        private string _archetypeTag = "BOOT";
        private SectorTheme _theme = SectorTheme.PhosphorGreen;

        private int _width = 50;
        private int _height = 16;
        private char[,] _grid;

        private readonly HashSet<int> _dirtySectors = new HashSet<int>();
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
        private float _rstConfirmTimer;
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
        private Text _sectorTitleText;
        private Text _themeBtnText;
        private Image _saveBtnBorder;
        private Text _saveBtnText;
        private Text _widthText;
        private Text _heightText;
        private Text _undoBtnText;
        private Text _redoBtnText;
        private Image _rstBtnBorder;
        private Text _rstBtnText;
        private GameObject _normalStatusGroup;
        private Text _brushStatusText;
        private Text _coordStatusText;
        private Text _statsStatusText;
        private Text _toastText;
        private PaletteSlotUI[] _paletteSlots;

        public bool IsOpen => _isOpen;

        public void OpenEditor(int sectorIndex)
        {
            SectorBuilder.EnsureRepositoryLoaded();
            if (_crtRaycaster == null)
                _crtRaycaster = FindAnyObjectByType<CrtGraphicRaycaster>();
            if (_parallax == null)
                _parallax = FindAnyObjectByType<CodeParallaxBackground>();

            EnsureUiBuilt();
            EnsureWorldVisualsBuilt();

            _dirtySectors.Clear();
            _isInPlaytest = false;
            _isOpen = true;
            _suppressHotkeyFrame = Time.frameCount;
            _rstConfirmTimer = 0f;
            _exitConfirmTimer = 0f;
            _toastTimer = 0f;

            if (_editorUiRoot != null) _editorUiRoot.SetActive(true);
            if (_editorWorldRoot != null) _editorWorldRoot.gameObject.SetActive(true);

            _cameraRig?.SetEditorMode(true);
            LoadSectorIntoEditor(Mathf.Clamp(sectorIndex, 0, Mathf.Max(0, SectorRepository.SectorCount - 1)), fitCamera: true);
            _bezel?.SetKeyHintText(EditorKeyHintText);
            ShowToast("MAP EDITOR READY // TAB:TEST  CTRL+S:SAVE", RetroPalette.PhosphorBright, 2.2f);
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
            ShowToast("BACK TO EDITOR", RetroPalette.AmberBright, 1.2f);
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

            if (_rstConfirmTimer > 0f)
            {
                _rstConfirmTimer -= dt;
                if (_rstConfirmTimer <= 0f)
                {
                    _rstConfirmTimer = 0f;
                    RefreshTopBar();
                }
            }

            if (_exitConfirmTimer > 0f)
            {
                _exitConfirmTimer -= dt;
                if (_exitConfirmTimer <= 0f)
                    _exitConfirmTimer = 0f;
            }
        }

        private void HandleKeyboard(Keyboard kb, float dt)
        {
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            if (ctrl && kb.sKey.wasPressedThisFrame)
            {
                SaveAllSectors();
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
                SwitchSector(-1);
                return;
            }
            if (kb.rightBracketKey.wasPressedThisFrame)
            {
                SwitchSector(1);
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

        private void LoadSectorIntoEditor(int index, bool fitCamera)
        {
            FinishActiveStroke();
            _sectorIndex = Mathf.Clamp(index, 0, Mathf.Max(0, SectorRepository.SectorCount - 1));
            SectorDefinition def = SectorRepository.GetSector(_sectorIndex);
            _codeName = def.CodeName ?? $"SECTOR_{_sectorIndex + 1:00}";
            _displayTitle = def.DisplayTitle ?? _codeName;
            _archetypeTag = def.ArchetypeTag ?? "CUSTOM";
            _theme = def.Theme;

            _undoStack.Clear();
            _redoStack.Clear();
            _rstConfirmTimer = 0f;

            ApplyRowsToGrid(def.Rows);
            RebuildGridVisuals();
            _parallax?.ApplyTheme(_theme);
            RecomputeStats();

            if (fitCamera) FitCameraToGrid();
            else ClampCameraPos();

            RefreshTopBar();
            RefreshStatusBar();
            UpdateCursorVisual();
        }

        private void CommitCurrentSectorToRepository()
        {
            if (_grid == null) return;
            SectorRepository.SetSector(_sectorIndex, BuildDraftDefinition());
        }

        private SectorDefinition BuildDraftDefinition()
        {
            string[] rows = new string[_height];
            char[] buf = new char[_width];
            for (int r = 0; r < _height; r++)
            {
                for (int c = 0; c < _width; c++)
                    buf[c] = _grid[r, c];
                rows[r] = new string(buf);
            }
            return new SectorDefinition(_codeName, _displayTitle, _archetypeTag, _theme, rows);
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
                    _grid[r, c] = c < row.Length ? row[c] : '.';
                }
            }
        }

        private void SwitchSector(int delta)
        {
            FinishActiveStroke();
            int count = SectorRepository.SectorCount;
            if (count <= 0) return;

            CommitCurrentSectorToRepository();
            int next = (_sectorIndex + delta + count) % count;
            if (next == _sectorIndex) return;

            RetroAudioManager.Instance?.PlayUiClick();
            LoadSectorIntoEditor(next, fitCamera: true);
            ShowToast($"LOADED S{next + 1:00} // {GetShortName(_codeName)}", RetroPalette.PhosphorMain, 1.1f);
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
            ShowToast($"THEME -> {GetThemeLabel(_theme)}", GetThemeColor(_theme), 1.0f);
        }

        private void ResizeGrid(int newW, int newH)
        {
            FinishActiveStroke();
            newW = Mathf.Clamp(newW, MinWidth, MaxWidth);
            newH = Mathf.Clamp(newH, MinHeight, MaxHeight);
            if (newW == _width && newH == _height)
            {
                ShowToast($"SIZE LIMIT ({MinWidth}-{MaxWidth} x {MinHeight}-{MaxHeight})", RetroPalette.AmberAccent, 1.1f);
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
                ShowToast($"RESIZED {_width}x{_height} // MISSING [S] & [E]", RetroPalette.AmberBright, 2.4f);
            else if (_statSpawns == 0)
                ShowToast($"RESIZED {_width}x{_height} // MISSING [S] SPAWN", RetroPalette.AmberBright, 2.4f);
            else if (_statExits == 0)
                ShowToast($"RESIZED {_width}x{_height} // MISSING [E] EXIT", RetroPalette.AmberBright, 2.4f);
            else
                ShowToast($"RESIZED TO {_width}x{_height}", RetroPalette.PhosphorBright, 1.0f);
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
                ShowToast("BORDER SEALED // RE-PLACE [S] & [E]!", RetroPalette.AmberBright, 2.4f);
            else if (_statSpawns == 0)
                ShowToast("BORDER SEALED // RE-PLACE [S] SPAWN!", RetroPalette.AmberBright, 2.4f);
            else if (_statExits == 0)
                ShowToast("BORDER SEALED // RE-PLACE [E] EXIT!", RetroPalette.AmberBright, 2.4f);
            else
                ShowToast("OUTER # BORDER SEALED", RetroPalette.PhosphorBright, 1.2f);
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
            ShowToast("CLEARED INTERIOR (KEPT # S E)", RetroPalette.AmberBright, 1.4f);
        }

        private void ResetSectorClicked()
        {
            FinishActiveStroke();
            if (_rstConfirmTimer <= 0f)
            {
                _rstConfirmTimer = 3.0f;
                RetroAudioManager.Instance?.PlayUiClick();
                RefreshTopBar();
                ShowToast("CLICK RST AGAIN TO RESTORE DEFAULT", RetroPalette.CrimsonHazard, 2.8f);
                return;
            }

            _rstConfirmTimer = 0f;
            PushUndoSnapshot();
            SectorDefinition def = SectorRepository.ResetSectorToDefault(_sectorIndex);
            _codeName = def.CodeName;
            _displayTitle = def.DisplayTitle;
            _archetypeTag = def.ArchetypeTag;
            _theme = def.Theme;
            ApplyRowsToGrid(def.Rows);
            MarkCurrentDirty();
            RebuildGridVisuals();
            _parallax?.ApplyTheme(_theme);
            RecomputeStats();
            FitCameraToGrid();
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshTopBar();
            RefreshStatusBar();
            ShowToast($"RESTORED DEFAULT S{_sectorIndex + 1:00} (UNSAVED)", RetroPalette.AmberBright, 1.8f);
        }

        private void CopySectorJson()
        {
            string json = SectorRepository.ExportSectorJson(BuildDraftDefinition());
            GUIUtility.systemCopyBuffer = json;
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast($"COPIED S{_sectorIndex + 1:00} JSON TO CLIPBOARD", RetroPalette.PhosphorBright, 1.6f);
        }

        private void SaveAllSectors()
        {
            FinishActiveStroke();
            CommitCurrentSectorToRepository();
            if (SectorRepository.SaveAll(out string savedPath))
            {
                _dirtySectors.Clear();
                _exitConfirmTimer = 0f;
                RetroAudioManager.Instance?.PlayCheckpoint();
                RefreshTopBar();
                ShowToast($"SAVED ALL -> {System.IO.Path.GetFileName(savedPath)}", RetroPalette.PhosphorBright, 2.2f);
            }
            else
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("SAVE FAILED! CHECK CONSOLE", RetroPalette.CrimsonHazard, 2.5f);
            }
        }

        private void LaunchPlaytest()
        {
            FinishActiveStroke();
            if (_gameManager == null)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("GAME MANAGER MISSING", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }
            RecomputeStats();
            if (_statSpawns != 1)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("NEED EXACTLY 1 [S] SPAWN", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }
            if (_statExits <= 0)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("NEED AT LEAST 1 [E] EXIT", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }
            if (_statBosses > 1)
            {
                RetroAudioManager.Instance?.PlayLocked();
                ShowToast("AT MOST 1 [@] BOSS ALLOWED", RetroPalette.CrimsonHazard, 2.0f);
                return;
            }

            CommitCurrentSectorToRepository();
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

            _gameManager.StartEditorPlaytest(draft, _sectorIndex);
        }

        private void TryExitToMenu()
        {
            FinishActiveStroke();
            if (_dirtySectors.Count > 0 && _exitConfirmTimer <= 0f)
            {
                _exitConfirmTimer = 3.0f;
                RetroAudioManager.Instance?.PlayUiClick();
                ShowToast("UNSAVED! PRESS ESC/MENU AGAIN OR SAVE", RetroPalette.AmberBright, 2.8f);
                return;
            }

            if (_dirtySectors.Count > 0)
            {
                SectorRepository.ReloadFromDisk();
                _dirtySectors.Clear();
            }

            _exitConfirmTimer = 0f;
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
                ShowToast("NOTHING TO UNDO", RetroPalette.AmberAccent, 0.9f);
                return;
            }
            _redoStack.Add(CaptureSnapshot());
            EditorSnapshot snap = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);
            RestoreSnapshot(snap);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast("UNDO", RetroPalette.PhosphorMain, 0.7f);
        }

        private void Redo()
        {
            FinishActiveStroke();
            if (_redoStack.Count == 0)
            {
                ShowToast("NOTHING TO REDO", RetroPalette.AmberAccent, 0.9f);
                return;
            }
            _undoStack.Add(CaptureSnapshot());
            EditorSnapshot snap = _redoStack[_redoStack.Count - 1];
            _redoStack.RemoveAt(_redoStack.Count - 1);
            RestoreSnapshot(snap);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast("REDO", RetroPalette.PhosphorMain, 0.7f);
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
            _dirtySectors.Add(_sectorIndex);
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
                ShowToast($"PICKED [{ch}] {GetTileName(ch)}", RetroPalette.AmberBright, 1.0f);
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
                ShowToast($"[{_activeBrush}] {GetTileName(_activeBrush)} (NO ROT)", RetroPalette.PhosphorMain, 0.9f);
                return;
            }

            SelectBrushChar(next, showMessage: false);
            RetroAudioManager.Instance?.PlayUiClick();
            ShowToast($"BRUSH -> [{next}] {GetTileName(next)}", RetroPalette.AmberBright, 0.95f);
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
            CreateButton(topBar.transform, "PrevSector", "<", 6f, -3f, 28f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, () => SwitchSector(-1), out _, out _);

            GameObject titleBox = CreateUi("SectorTitleBox", topBar.transform);
            SetTopLeft(titleBox.GetComponent<RectTransform>(), 38f, -3f, 272f, 20f);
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
            _sectorTitleText = CreateText("SectorTitle", titleFill.transform, "S01 BOOT_SECTOR", 8, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            StretchInset(_sectorTitleText.rectTransform, 0f);

            CreateButton(topBar.transform, "NextSector", ">", 314f, -3f, 28f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, () => SwitchSector(1), out _, out _);

            CreateButton(topBar.transform, "ThemeBtn", "THM:GRN", 348f, -3f, 86f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, CycleTheme, out _, out _themeBtnText);

            CreateButton(topBar.transform, "SaveBtn", "SAVE", 440f, -3f, 84f, 20f,
                RetroPalette.PhosphorMain, RetroPalette.PhosphorBright, SaveAllSectors, out _saveBtnBorder, out _saveBtnText);

            CreateButton(topBar.transform, "TestBtn", "TEST", 530f, -3f, 84f, 20f,
                RetroPalette.AmberAccent, RetroPalette.AmberBright, LaunchPlaytest, out _, out _);

            CreateButton(topBar.transform, "MenuBtn", "MENU", 620f, -3f, 84f, 20f,
                RetroPalette.PhosphorDark, RetroPalette.AmberAccent, TryExitToMenu, out _, out _);

            // Row 2 (y=-25, height=18, centered 666px wide -> start x=23)
            float x = 23f;
            CreateButton(topBar.transform, "WMinus", "W-", x, -25f, 28f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width - 2, _height), out _, out _);
            x += 31f;
            _widthText = CreateReadoutChip(topBar.transform, "WidthVal", x, -25f, 52f, 18f, "W:50");
            x += 55f;
            CreateButton(topBar.transform, "WPlus", "W+", x, -25f, 28f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width + 2, _height), out _, out _);
            x += 40f;

            CreateButton(topBar.transform, "HMinus", "H-", x, -25f, 28f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width, _height - 1), out _, out _);
            x += 31f;
            _heightText = CreateReadoutChip(topBar.transform, "HeightVal", x, -25f, 52f, 18f, "H:16");
            x += 55f;
            CreateButton(topBar.transform, "HPlus", "H+", x, -25f, 28f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, () => ResizeGrid(_width, _height + 1), out _, out _);
            x += 42f;

            CreateButton(topBar.transform, "UndoBtn", "UNDO", x, -25f, 64f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, Undo, out _, out _undoBtnText);
            x += 70f;
            CreateButton(topBar.transform, "RedoBtn", "REDO", x, -25f, 64f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, Redo, out _, out _redoBtnText);
            x += 76f;

            CreateButton(topBar.transform, "BdrBtn", "BDR", x, -25f, 62f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorMain, SealBorderWalls, out _, out _);
            x += 68f;
            CreateButton(topBar.transform, "ClrBtn", "CLR", x, -25f, 62f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.AmberAccent, ClearInterior, out _, out _);
            x += 68f;
            CreateButton(topBar.transform, "RstBtn", "RST", x, -25f, 62f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.CrimsonHazard, ResetSectorClicked, out _rstBtnBorder, out _rstBtnText);
            x += 68f;
            CreateButton(topBar.transform, "CpyBtn", "CPY", x, -25f, 62f, 18f,
                RetroPalette.PhosphorDark, RetroPalette.PhosphorBright, CopySectorJson, out _, out _);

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

            _brushStatusText = CreateText("BrushStatus", _normalStatusGroup.transform, "[#] SOLID", 8, RetroPalette.AmberBright, TextAnchor.MiddleLeft);
            _brushStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _brushStatusText.rectTransform.anchorMax = new Vector2(0.34f, 1f);
            _brushStatusText.rectTransform.offsetMin = new Vector2(8f, 0f);
            _brushStatusText.rectTransform.offsetMax = Vector2.zero;

            _coordStatusText = CreateText("CoordStatus", _normalStatusGroup.transform, "(X:-- Y:--)", 8, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            _coordStatusText.rectTransform.anchorMin = new Vector2(0.34f, 0f);
            _coordStatusText.rectTransform.anchorMax = new Vector2(0.56f, 1f);
            _coordStatusText.rectTransform.offsetMin = Vector2.zero;
            _coordStatusText.rectTransform.offsetMax = Vector2.zero;

            _statsStatusText = CreateText("StatsStatus", _normalStatusGroup.transform, "S:1 E:1 *:0  R:ROT TAB:TEST", 8, RetroPalette.PhosphorBright, TextAnchor.MiddleRight);
            _statsStatusText.rectTransform.anchorMin = new Vector2(0.56f, 0f);
            _statsStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _statsStatusText.rectTransform.offsetMin = Vector2.zero;
            _statsStatusText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            _toastText = CreateText("ToastText", bottomBar.transform, "", 8, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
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
                    Text rotTxt = CreateText("RotLbl", innerGo.transform, "R", 8, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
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

            bool currentDirty = _dirtySectors.Contains(_sectorIndex);
            bool anyDirty = _dirtySectors.Count > 0;
            string shortName = GetShortName(_codeName);
            if (_sectorTitleText != null)
            {
                _sectorTitleText.text = $"S{_sectorIndex + 1:00} {shortName}{(currentDirty ? "*" : "")}";
                _sectorTitleText.color = currentDirty ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;
            }

            if (_themeBtnText != null)
            {
                _themeBtnText.text = $"THM:{GetThemeLabel(_theme)}";
                _themeBtnText.color = GetThemeColor(_theme);
            }

            if (_saveBtnBorder != null)
                _saveBtnBorder.color = anyDirty ? RetroPalette.AmberBright : RetroPalette.PhosphorMain;
            if (_saveBtnText != null)
                _saveBtnText.color = anyDirty ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;

            if (_widthText != null) _widthText.text = $"W:{_width}";
            if (_heightText != null) _heightText.text = $"H:{_height}";

            if (_undoBtnText != null)
                _undoBtnText.color = _undoStack.Count > 0 ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark;
            if (_redoBtnText != null)
                _redoBtnText.color = _redoStack.Count > 0 ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark;

            if (_rstBtnText != null)
                _rstBtnText.text = _rstConfirmTimer > 0f ? "RST?" : "RST";
            if (_rstBtnBorder != null)
                _rstBtnBorder.color = _rstConfirmTimer > 0f ? RetroPalette.CrimsonHazard : RetroPalette.PhosphorDark;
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
                        _brushStatusText.text = "[R] ROTATE BRUSH";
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
                _statsStatusText.text = $"S:{_statSpawns} E:{_statExits} *:{_statStars}  R:ROT TAB:TEST";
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
            Text t = CreateText(name, box.transform, initial, 8, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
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

            labelText = CreateText("Label", go.transform, label, 8, textColor, TextAnchor.MiddleCenter);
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

        private static string GetShortName(string code)
        {
            if (!string.IsNullOrEmpty(code) && code.Length > 3 &&
                char.IsDigit(code[0]) && char.IsDigit(code[1]) && code[2] == '_')
            {
                return code.Substring(3);
            }
            return code ?? "SECTOR";
        }

        private static string GetThemeLabel(SectorTheme theme)
        {
            return theme switch
            {
                SectorTheme.AmberTerminal => "AMB",
                SectorTheme.CrimsonAlert => "RED",
                _ => "GRN"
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
                '.' => "ERASE",
                '#' => "SOLID",
                '-' => "ONE-WAY",
                'M' => "MOVE-H",
                'V' => "MOVE-V",
                'C' => "CRUMBLE",
                'B' => "BOUNCE",
                'D' => "DASH NODE",
                '^' => "SPIKE UP",
                'v' => "SPIKE DN",
                '<' => "SPIKE LT",
                '>' => "SPIKE RT",
                'Z' => "LASER V-A",
                'z' => "LASER V-B",
                'H' => "LASER H-A",
                'h' => "LASER H-B",
                'L' => "TURRET L",
                'R' => "TURRET R",
                'U' => "TURRET U",
                'N' => "TURRET D",
                'O' => "SAW-H",
                'I' => "SAW-V",
                'G' => "DOOR CH0",
                'X' => "DOOR CH1",
                'P' => "SW CH0",
                'Q' => "SW CH1",
                '*' => "STAR",
                'S' => "SPAWN",
                '@' => "BOSS",
                'K' => "CHECKPT",
                'E' => "EXIT",
                _ => "UNKNOWN"
            };
        }
    }
}
