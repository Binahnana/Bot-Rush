using System.Collections.Generic;
using UnityEngine;

namespace Phosphor94
{
    public struct SectorDefinition
    {
        public string CodeName;
        public string DisplayTitle;
        public string[] Rows;

        public SectorDefinition(string codeName, string displayTitle, string[] rows)
        {
            CodeName = codeName;
            DisplayTitle = displayTitle;
            Rows = rows;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class SectorBuilder : MonoBehaviour
    {
        [Header("Tile & Object Sprites (16 PPU)")]
        [SerializeField] private Sprite _solidTopSprite;
        [SerializeField] private Sprite _solidBodySprite;
        [SerializeField] private Sprite _codeBlockASprite;
        [SerializeField] private Sprite _codeBlockBSprite;
        [SerializeField] private Sprite _crumbleSprite;
        [SerializeField] private Sprite _crumbleWarnSprite;
        [SerializeField] private Sprite _bounceIdleSprite;
        [SerializeField] private Sprite _bouncePressedSprite;
        [SerializeField] private Sprite _dashNodeSprite;
        [SerializeField] private Sprite _spikeUpSprite;
        [SerializeField] private Sprite _checkpointOffSprite;
        [SerializeField] private Sprite _checkpointOnSprite;
        [SerializeField] private Sprite _exitGateSprite;
        [SerializeField] private Sprite _turretSprite;
        [SerializeField] private Sprite _turretWarnSprite;
        [SerializeField] private Sprite _projectileSprite;
        [SerializeField] private Sprite _lightningEmitterSprite;
        [SerializeField] private Sprite _lightningBeam0Sprite;
        [SerializeField] private Sprite _lightningBeam1Sprite;
        [SerializeField] private Sprite _lightningWarnSprite;
        [SerializeField] private Sprite _patrolSawSprite;
        [SerializeField] private Sprite _doorSwitchOffSprite;
        [SerializeField] private Sprite _doorSwitchOnSprite;
        [SerializeField] private Sprite _securityDoorSprite;
        [SerializeField] private Sprite _starSprite;

        public Vector3 SpawnPosition { get; private set; }
        public Bounds CurrentBounds { get; private set; }
        public int SectorStarCount { get; private set; }
        public int SectorCount => Sectors.Length;
        public string GetSectorTitle(int index) => GetStaticSectorTitle(index);
        public string GetSectorCode(int index) => GetStaticSectorCode(index);

        public static int TotalSectors => Sectors.Length;
        public static string GetStaticSectorCode(int index) => Sectors[Mathf.Clamp(index, 0, Sectors.Length - 1)].CodeName;
        public static string GetStaticSectorTitle(int index) => Sectors[Mathf.Clamp(index, 0, Sectors.Length - 1)].DisplayTitle;

        public static string GetStaticSectorShortName(int index)
        {
            string code = GetStaticSectorCode(index);
            if (!string.IsNullOrEmpty(code) && code.Length > 3 &&
                char.IsDigit(code[0]) && char.IsDigit(code[1]) && code[2] == '_')
            {
                return code.Substring(3);
            }
            return code;
        }

        private Transform _levelRoot;
        private readonly List<CrumblePlatform> _crumblePlatforms = new List<CrumblePlatform>();
        private readonly List<DashRefreshNode> _dashNodes = new List<DashRefreshNode>();
        private readonly List<SectorExit> _exits = new List<SectorExit>();
        private readonly List<PulseTurret> _turrets = new List<PulseTurret>();
        private readonly List<LightningGate> _lightningGates = new List<LightningGate>();
        private readonly List<PatrolSaw> _patrolSaws = new List<PatrolSaw>();
        private readonly List<SecurityDoor> _securityDoors = new List<SecurityDoor>();
        private int _groundLayer;
        private int _hazardLayer;

        // Legend:
        // '#' = Solid tile (auto top/body/code block)
        // 'C' = Crumble platform
        // 'B' = Bounce pad (JMP^)
        // 'D' = Dash refresh node ([+])
        // '^' 'v' '<' '>' = Directional crimson hazard spikes
        // 'Z' / 'z' = Vertical LightningGate (merged; 'z' = phase B)
        // 'H' / 'h' = Horizontal LightningGate (merged; 'h' = phase B)
        // 'L' / 'R' = PulseTurret shooting left / right
        // 'O' / 'I' = PatrolSaw horizontal / vertical (auto-scans up to 3 tiles)
        // 'G' / 'X' = SecurityDoor channel 0 / channel 1 (merged)
        // 'P' / 'Q' = DoorSwitch channel 0 / channel 1
        // '*' = Collectible star
        // 'S' = Player start spawn
        // 'K' = Checkpoint (SAVE)
        // 'E' = Exit gate (RET 0;)
        // '.' = Empty air
        private static readonly SectorDefinition[] Sectors =
        {
            // SECTOR 01: 48 x 16 — Intro w/ stars, vertical lightning gate, switch+door, turret, bounce, crumble, dash, exit
            new SectorDefinition("01_BOOT_SECTOR", "SECTOR 01 // BOOT_SECTOR", new[]
            {
                "################################################",
                "#..................................#...........#",
                "#..................................#...........#",
                "#........................*..P......#...........#",
                "#.......................#####......#...........#",
                "#..................................#....*......#",
                "#.......................Z....###...G..........L#",
                "#.......................Z..........G...D.......#",
                "#.......................Z.....K..#.G.......E...#",
                "#..................######.CC.#######.....#######",
                "#..............................................#",
                "#...........*..................................#",
                "#..S.............B.............................#",
                "###########...#####............................#",
                "###########^^^#####^^^^^^^^^^^^^^^^^^^^^^^^^^^^#",
                "################################################"
            }),

            // SECTOR 02: 52 x 18 — Patrol saw, wall-jump shaft w/ HHH gate, turret vault w/ switch+bounce, alternating Z/z gates, 3 stars
            new SectorDefinition("02_STACK_OVERFLOW", "SECTOR 02 // STACK_OVERFLOW", new[]
            {
                "####################################################",
                "#..................................#...............#",
                "#..................................#...............#",
                "#..................................#...............#",
                "#..................................#...............#",
                "#...................*..............#.....*.........#",
                "#.................#####.....K......G..Z..D..z...E..#",
                "#..........................###.....G..Z.....z.######",
                "#......................#...#.......G..Z.....z......#",
                "#......................#HHH#..###..####.....##.....#",
                "#......................#...#.......#...............#",
                "#......................#...#R.*..PB#...............#",
                "#......................#...#########...............#",
                "#..S........O..............#.......#...............#",
                "#######..CC...CC..####..####.......#...............#",
                "######............####..####.......#...............#",
                "######^^^^^^^^^^^^^^^^^^^^^^.......^^^^^^^^^^^^^^^^#",
                "####################################################"
            }),

            // SECTOR 03: 56 x 18 — Vertical saw, wall-jump chimney w/ side spike & HHH, turret-guarded switch deck, alternating Z/z + horizontal saw, 3 stars
            new SectorDefinition("03_KERNEL_PANIC", "SECTOR 03 // KERNEL_PANIC", new[]
            {
                "########################################################",
                "#......................................#...............#",
                "#......................................#...............#",
                "#......................................#...............#",
                "#............................*..P.....L#...............#",
                "#............................######....#.......*.......#",
                "#.....................#................G.Z.............#",
                "#.....................#................G.Z..D....D.z...#",
                "#.....................#.......K....B...G.Z.........z.E.#",
                "#.........*...........#...##############.###..O..#######",
                "#.....................#HHH#............#...............#",
                "#.........I...........#..<#............#...............#",
                "#..S...CC..CC..##..#......#............#...............#",
                "#####..........##..#......#............#...............#",
                "#####.................#####............#...............#",
                "#####..................................#...............#",
                "#####^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^#",
                "########################################################"
            })
        };

        private void Awake()
        {
            _groundLayer = LayerMask.NameToLayer("Ground");
            if (_groundLayer < 0) _groundLayer = 0;
            _hazardLayer = LayerMask.NameToLayer("Hazard");
            if (_hazardLayer < 0) _hazardLayer = 0;
        }

        public void LoadSector(int index)
        {
            ClearCurrentLevel();

            index = Mathf.Clamp(index, 0, Sectors.Length - 1);
            SectorDefinition def = Sectors[index];
            string[] rows = def.Rows;
            int height = rows.Length;
            int width = rows[0].Length;

            _levelRoot = new GameObject($"Sector_{index + 1}_{def.CodeName}").transform;
            _levelRoot.SetParent(transform, false);

            SpawnPosition = new Vector3(2f, 3f, 0f);
            SectorStarCount = 0;
            CurrentBounds = new Bounds(
                new Vector3((width - 1) * 0.5f, (height - 1) * 0.5f, 0f),
                new Vector3(width, height, 10f)
            );

            bool[,] consumed = new bool[height, width];
            int starCounter = 0;
            int turretCounter = 0;

            for (int r = 0; r < height; r++)
            {
                string row = rows[r];
                int worldY = height - 1 - r;
                for (int c = 0; c < row.Length; c++)
                {
                    if (consumed[r, c]) continue;
                    char ch = row[c];
                    if (ch == '.') continue;

                    Vector3 pos = new Vector3(c, worldY, 0f);
                    switch (ch)
                    {
                        case '#':
                        {
                            bool hasAbove = (r > 0 && c < rows[r - 1].Length && rows[r - 1][c] == '#');
                            SpawnSolidTile(pos, c, r, hasAbove);
                            break;
                        }
                        case 'C':
                            SpawnCrumbleTile(pos);
                            break;
                        case 'B':
                            SpawnBouncePad(pos);
                            break;
                        case 'D':
                            SpawnDashNode(pos);
                            break;
                        case '^':
                            SpawnSpike(pos, 0f);
                            break;
                        case 'v':
                            SpawnSpike(pos, 180f);
                            break;
                        case '<':
                            SpawnSpike(pos, 90f);
                            break;
                        case '>':
                            SpawnSpike(pos, -90f);
                            break;
                        case 'Z':
                        case 'z':
                        {
                            int len = 0;
                            while (r + len < height && c < rows[r + len].Length && rows[r + len][c] == ch && !consumed[r + len, c])
                            {
                                consumed[r + len, c] = true;
                                len++;
                            }
                            float centerY = worldY - (len - 1) * 0.5f;
                            SpawnLightningGate(new Vector3(c, centerY, 0f), true, len, ch == 'z');
                            break;
                        }
                        case 'H':
                        case 'h':
                        {
                            int len = 0;
                            while (c + len < row.Length && row[c + len] == ch && !consumed[r, c + len])
                            {
                                consumed[r, c + len] = true;
                                len++;
                            }
                            float centerX = c + (len - 1) * 0.5f;
                            SpawnLightningGate(new Vector3(centerX, worldY, 0f), false, len, ch == 'h');
                            break;
                        }
                        case 'G':
                        case 'X':
                        {
                            int channel = ch == 'G' ? 0 : 1;
                            bool vertical = (r + 1 < height && c < rows[r + 1].Length && rows[r + 1][c] == ch && !consumed[r + 1, c]);
                            if (vertical)
                            {
                                int len = 0;
                                while (r + len < height && c < rows[r + len].Length && rows[r + len][c] == ch && !consumed[r + len, c])
                                {
                                    consumed[r + len, c] = true;
                                    len++;
                                }
                                float centerY = worldY - (len - 1) * 0.5f;
                                SpawnSecurityDoor(new Vector3(c, centerY, 0f), channel, true, len);
                            }
                            else
                            {
                                int len = 0;
                                while (c + len < row.Length && row[c + len] == ch && !consumed[r, c + len])
                                {
                                    consumed[r, c + len] = true;
                                    len++;
                                }
                                float centerX = c + (len - 1) * 0.5f;
                                SpawnSecurityDoor(new Vector3(centerX, worldY, 0f), channel, false, len);
                            }
                            break;
                        }
                        case 'L':
                            SpawnTurret(pos, Vector2.left, (turretCounter++) * 0.65f);
                            break;
                        case 'R':
                            SpawnTurret(pos, Vector2.right, (turretCounter++) * 0.65f);
                            break;
                        case 'O':
                            SpawnPatrolSaw(rows, r, c, worldY, horizontal: true);
                            break;
                        case 'I':
                            SpawnPatrolSaw(rows, r, c, worldY, horizontal: false);
                            break;
                        case 'P':
                            SpawnDoorSwitch(pos, 0);
                            break;
                        case 'Q':
                            SpawnDoorSwitch(pos, 1);
                            break;
                        case '*':
                            SpawnStar(pos, starCounter++);
                            break;
                        case 'S':
                            SpawnPosition = pos + Vector3.up * 0.1f;
                            break;
                        case 'K':
                            SpawnCheckpoint(pos);
                            break;
                        case 'E':
                            SpawnExitGate(pos);
                            break;
                    }
                }
            }

            SectorStarCount = starCounter;

            // Build clean safety borders so player can never leave world bounds
            if (RetroCameraRig.Instance != null)
            {
                RetroCameraRig.Instance.SetLevelBounds(CurrentBounds);
            }
        }

        public bool UnlockDoorChannel(int channel)
        {
            bool openedAny = false;
            for (int i = 0; i < _securityDoors.Count; i++)
            {
                SecurityDoor door = _securityDoors[i];
                if (door != null && door.Channel == channel && !door.IsOpen)
                {
                    door.OpenDoor();
                    openedAny = true;
                }
            }
            return openedAny;
        }

        public void ResetDynamicObjects()
        {
            for (int i = 0; i < _crumblePlatforms.Count; i++)
            {
                if (_crumblePlatforms[i] != null)
                    _crumblePlatforms[i].ResetImmediate();
            }

            for (int i = 0; i < _dashNodes.Count; i++)
            {
                if (_dashNodes[i] != null)
                    _dashNodes[i].ResetImmediate();
            }

            for (int i = 0; i < _exits.Count; i++)
            {
                if (_exits[i] != null)
                    _exits[i].ResetGate();
            }

            for (int i = 0; i < _turrets.Count; i++)
            {
                if (_turrets[i] != null)
                    _turrets[i].ResetImmediate();
            }

            for (int i = 0; i < _lightningGates.Count; i++)
            {
                if (_lightningGates[i] != null)
                    _lightningGates[i].ResetImmediate();
            }

            for (int i = 0; i < _patrolSaws.Count; i++)
            {
                if (_patrolSaws[i] != null)
                    _patrolSaws[i].ResetImmediate();
            }
        }

        private void ClearCurrentLevel()
        {
            _crumblePlatforms.Clear();
            _dashNodes.Clear();
            _exits.Clear();
            _turrets.Clear();
            _lightningGates.Clear();
            _patrolSaws.Clear();
            _securityDoors.Clear();
            SectorStarCount = 0;

            if (_levelRoot != null)
            {
                Destroy(_levelRoot.gameObject);
                _levelRoot = null;
            }
        }

        private void SpawnSolidTile(Vector3 pos, int c, int r, bool hasAbove)
        {
            GameObject go = new GameObject($"Tile_{c}_{r}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;
            go.layer = _groundLayer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            if (!hasAbove && _solidTopSprite != null)
            {
                sr.sprite = _solidTopSprite;
            }
            else
            {
                int hash = (c * 73 + r * 139) & 7;
                if (hash == 0 && _codeBlockASprite != null) sr.sprite = _codeBlockASprite;
                else if (hash == 3 && _codeBlockBSprite != null) sr.sprite = _codeBlockBSprite;
                else sr.sprite = _solidBodySprite;
            }
            sr.sortingOrder = 0;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
        }

        private void SpawnCrumbleTile(Vector3 pos)
        {
            GameObject go = new GameObject("CrumbleTile");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;
            go.layer = _groundLayer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _crumbleSprite;
            sr.sortingOrder = 2;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            CrumblePlatform cp = go.AddComponent<CrumblePlatform>();
            cp.Configure(_crumbleSprite, _crumbleWarnSprite);
            _crumblePlatforms.Add(cp);
        }

        private void SpawnBouncePad(Vector3 pos)
        {
            GameObject go = new GameObject("BouncePad");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;
            go.layer = 0; // Default layer (never Ground!)

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _bounceIdleSprite;
            sr.sortingOrder = 5;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.92f, 0.72f);
            col.offset = new Vector2(0f, -0.14f);

            BouncePad bp = go.AddComponent<BouncePad>();
            bp.Configure(_bounceIdleSprite, _bouncePressedSprite);
        }

        private void SpawnDashNode(Vector3 pos)
        {
            GameObject go = new GameObject("DashRefreshNode");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _dashNodeSprite;
            sr.sortingOrder = 6;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.56f;

            DashRefreshNode node = go.AddComponent<DashRefreshNode>();
            _dashNodes.Add(node);
        }

        private void SpawnSpike(Vector3 pos, float zRot)
        {
            GameObject go = new GameObject("HazardSpike");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);
            go.layer = _hazardLayer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _spikeUpSprite;
            sr.sortingOrder = 4;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            // Generous forgiving inner hitbox
            col.size = new Vector2(0.56f, 0.46f);
            col.offset = new Vector2(0f, -0.18f);

            go.AddComponent<HazardSpike>();
        }

        private void SpawnCheckpoint(Vector3 pos)
        {
            GameObject go = new GameObject("Checkpoint");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos + Vector3.up * 0.25f;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _checkpointOffSprite;
            sr.sortingOrder = 3;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.9f, 1.5f);

            Checkpoint cp = go.AddComponent<Checkpoint>();
            cp.Configure(_checkpointOffSprite, _checkpointOnSprite);
        }

        private void SpawnExitGate(Vector3 pos)
        {
            GameObject go = new GameObject("ExitGate");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos + Vector3.up * 0.5f;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _exitGateSprite;
            sr.sortingOrder = 3;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.1f, 1.8f);

            SectorExit exit = go.AddComponent<SectorExit>();
            _exits.Add(exit);
        }

        private void SpawnTurret(Vector3 pos, Vector2 fireDir, float phaseOffset)
        {
            GameObject go = new GameObject($"PulseTurret_{(fireDir.x < 0 ? "L" : "R")}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;
            go.layer = _groundLayer;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            PulseTurret turret = go.AddComponent<PulseTurret>();
            LayerMask groundMask = 1 << _groundLayer;
            turret.Configure(fireDir, _turretSprite, _turretWarnSprite, _projectileSprite, _hazardLayer, groundMask, phaseOffset);
            _turrets.Add(turret);
        }

        private void SpawnLightningGate(Vector3 centerPos, bool vertical, int tileLength, bool phaseB)
        {
            GameObject go = new GameObject($"LightningGate_{(vertical ? "V" : "H")}_{(phaseB ? "B" : "A")}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = centerPos;
            go.layer = _hazardLayer;

            LightningGate gate = go.AddComponent<LightningGate>();
            gate.Configure(
                vertical,
                tileLength,
                phaseB,
                _lightningEmitterSprite,
                _lightningBeam0Sprite,
                _lightningBeam1Sprite,
                _lightningWarnSprite,
                _hazardLayer);
            _lightningGates.Add(gate);
        }

        private static bool IsSawBlocker(string[] rows, int r, int c)
        {
            if (r < 0 || r >= rows.Length) return true;
            if (c < 0 || c >= rows[r].Length) return true;
            char ch = rows[r][c];
            return ch == '#' || ch == 'L' || ch == 'R' || ch == 'G' || ch == 'X';
        }

        private void SpawnPatrolSaw(string[] rows, int r, int c, int worldY, bool horizontal)
        {
            int minOffset = 0;
            int maxOffset = 0;
            if (horizontal)
            {
                for (int d = 1; d <= 3; d++)
                {
                    if (IsSawBlocker(rows, r, c - d)) break;
                    minOffset = -d;
                }
                for (int d = 1; d <= 3; d++)
                {
                    if (IsSawBlocker(rows, r, c + d)) break;
                    maxOffset = d;
                }
            }
            else
            {
                for (int d = 1; d <= 3; d++)
                {
                    if (IsSawBlocker(rows, r - d, c)) break;
                    maxOffset = d; // row up = worldY + d
                }
                for (int d = 1; d <= 3; d++)
                {
                    if (IsSawBlocker(rows, r + d, c)) break;
                    minOffset = -d; // row down = worldY - d
                }
            }

            Vector3 pointA = horizontal
                ? new Vector3(c + minOffset, worldY, 0f)
                : new Vector3(c, worldY + minOffset, 0f);
            Vector3 pointB = horizontal
                ? new Vector3(c + maxOffset, worldY, 0f)
                : new Vector3(c, worldY + maxOffset, 0f);

            GameObject go = new GameObject($"PatrolSaw_{(horizontal ? "H" : "V")}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = pointA;
            go.layer = _hazardLayer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _patrolSawSprite;
            sr.sortingOrder = 7;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.36f;

            PatrolSaw saw = go.AddComponent<PatrolSaw>();
            saw.Configure(pointA, pointB, 3.2f);
            _patrolSaws.Add(saw);
        }

        private void SpawnSecurityDoor(Vector3 centerPos, int channel, bool vertical, int tileLength)
        {
            GameObject go = new GameObject($"SecurityDoor_Ch{channel}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = centerPos;
            go.layer = _groundLayer;

            SecurityDoor door = go.AddComponent<SecurityDoor>();
            door.Configure(channel, vertical, tileLength, _securityDoorSprite);
            _securityDoors.Add(door);
        }

        private void SpawnDoorSwitch(Vector3 pos, int channel)
        {
            GameObject go = new GameObject($"DoorSwitch_Ch{channel}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _doorSwitchOffSprite;
            sr.sortingOrder = 5;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.88f, 0.88f);

            DoorSwitch sw = go.AddComponent<DoorSwitch>();
            sw.Configure(channel, _doorSwitchOffSprite, _doorSwitchOnSprite);
        }

        private void SpawnStar(Vector3 pos, int starIndex)
        {
            GameObject go = new GameObject($"CollectibleStar_{starIndex}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = pos;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _starSprite;
            sr.sortingOrder = 6;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.50f;

            CollectibleStar star = go.AddComponent<CollectibleStar>();
            star.Configure(starIndex, _starSprite);
        }
    }
}
