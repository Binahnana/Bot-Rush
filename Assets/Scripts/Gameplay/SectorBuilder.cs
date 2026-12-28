using System.Collections.Generic;
using UnityEngine;

namespace Phosphor94
{
    public enum SectorTheme
    {
        PhosphorGreen,
        AmberTerminal,
        CrimsonAlert
    }

    public struct SectorDefinition
    {
        public string CodeName;
        public string DisplayTitle;
        public string ArchetypeTag;
        public SectorTheme Theme;
        public string[] Rows;

        public SectorDefinition(string codeName, string displayTitle, string archetypeTag, SectorTheme theme, string[] rows)
        {
            CodeName = codeName;
            DisplayTitle = displayTitle;
            ArchetypeTag = archetypeTag;
            Theme = theme;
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
        [SerializeField] private Sprite _oneWayPlatformSprite;
        [SerializeField] private Sprite _movingPlatformSprite;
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
        public string GetSectorTag(int index) => GetStaticSectorTag(index);
        public SectorTheme GetSectorTheme(int index) => GetStaticSectorTheme(index);

        public static int TotalSectors => Sectors.Length;
        public static string GetStaticSectorCode(int index) => Sectors[Mathf.Clamp(index, 0, Sectors.Length - 1)].CodeName;
        public static string GetStaticSectorTitle(int index) => Sectors[Mathf.Clamp(index, 0, Sectors.Length - 1)].DisplayTitle;
        public static string GetStaticSectorTag(int index) => Sectors[Mathf.Clamp(index, 0, Sectors.Length - 1)].ArchetypeTag;
        public static SectorTheme GetStaticSectorTheme(int index) => Sectors[Mathf.Clamp(index, 0, Sectors.Length - 1)].Theme;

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
        private readonly List<MovingPlatform> _movingPlatforms = new List<MovingPlatform>();
        private int _groundLayer;
        private int _hazardLayer;

        // Legend:
        // '#' = Solid tile (auto top/body/code block)
        // '-' = One-way jump-through platform
        // 'M' = Horizontal moving platform (merged; auto-scans up to 4 tiles)
        // 'V' = Vertical moving elevator (merged; auto-scans up to 4 tiles)
        // 'C' = Crumble platform
        // 'B' = Bounce pad (JMP^)
        // 'D' = Dash refresh node ([+])
        // '^' 'v' '<' '>' = Directional crimson hazard spikes
        // 'Z' / 'z' = Vertical LightningGate (merged; 'z' = phase B)
        // 'H' / 'h' = Horizontal LightningGate (merged; 'h' = phase B)
        // 'L' / 'R' / 'U' / 'N' = PulseTurret shooting left / right / up / down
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
            // SECTOR 01: 50 x 16 — Boot onboarding: safe start, one-way bridge (*), bounce pad, crumble + ceiling spikes (v), K, turret-guarded P->G (*), D + Z laser (*) -> E
            new SectorDefinition("01_BOOT_SECTOR", "SECTOR 01 // BOOT_SECTOR", "BOOT", SectorTheme.PhosphorGreen, new[]
            {
                "##################################################", // r=00
                "#..................................#.............#", // r=01
                "#..................................#.............#", // r=02
                "#..................................#.............#", // r=03
                "#......................*..P.......L#.............#", // r=04
                "#......................#####---#####.............#", // r=05
                "#.......................vvv........G......*......#", // r=06
                "#............................---...G..Z..D.......#", // r=07
                "#..............................K...G..Z.....E....#", // r=08
                "#.................####.CC.###########.Z..#########", // r=09
                "#........---*....................................#", // r=10
                "#................................................#", // r=11
                "#..S.............B...............................#", // r=12
                "########...###########...........................#", // r=13
                "########^^^###########^^^^^^^^^^^^^^^^^^^^^^^^^^^#", // r=14
                "##################################################"  // r=15
            }),

            // SECTOR 02: 56 x 18 — High-speed run + 4-tile wall-jump shaft (HHHH) + dual-layer one-way combat vault (L, P->G) + B/D alternating Z/z
            new SectorDefinition("02_STACK_OVERFLOW", "SECTOR 02 // STACK_OVERFLOW", "RUN", SectorTheme.PhosphorGreen, new[]
            {
                "########################################################", // r=00
                "#......................................#...............#", // r=01
                "#......................................#...............#", // r=02
                "#......................................#......*........#", // r=03
                "#......................................G...Z..D..z.....#", // r=04
                "#......................................G...Z.....z.....#", // r=05
                "#.............................K........G...Z.....z..E..#", // r=06
                "#.....................#....#######----####......########", // r=07
                "#.....................#....#............#..............#", // r=08
                "#................*....#....#............#..............#", // r=09
                "#.....................#HHHH#..P...B.*..L#..............#", // r=10
                "#...............---...#....##############..............#", // r=11
                "#.....................#....#............#..............#", // r=12
                "#...........---............#............#..............#", // r=13
                "#..S.............O.........#............#..............#", // r=14
                "########..CC..######.CC.####............#..............#", // r=15
                "########^^^^^^######^^^^####^^^^^^^^^^^^#^^^^^^^^^^^^^^#", // r=16
                "########################################################"  // r=17
            }),

            // SECTOR 03: 58 x 18 — Moving shuttles + vertical saw + classic v/^ spike dash corridor + L/U turret switch deck + CC/D finale
            new SectorDefinition("03_KERNEL_PANIC", "SECTOR 03 // KERNEL_PANIC", "GAUNTLET", SectorTheme.PhosphorGreen, new[]
            {
                "##########################################################", // r=00
                "#...............................................#........#", // r=01
                "#...............................................#........#", // r=02
                "#...............................................#........#", // r=03
                "#...............................................#........#", // r=04
                "#...............................................#........#", // r=05
                "#..........................................P...L#........#", // r=06
                "#................#####.........#############---##........#", // r=07
                "#................vvvvv.........vvvvv..vvvvv.....G........#", // r=08
                "#...........................................---.G...*....#", // r=09
                "#....................*..........................G..D..E..#", // r=10
                "#...................---..........---...D...######.CC.#####", // r=11
                "#................I................*.............#........#", // r=12
                "#..S.........................K..................#........#", // r=13
                "######...MM..........MM....#####^^^^^B^^^.^######........#", // r=14
                "######.....................##############U#######........#", // r=15
                "#######^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^#", // r=16
                "##########################################################"  // r=17
            }),

            // SECTOR 04: 34 x 32 — 5-story Amber Terminal climbing tower: MM + B + VV through HHHH + 4-tile wall-jump w/ side spikes + R turret + P->G -> top-left E
            new SectorDefinition("04_MEMORY_TOWER", "SECTOR 04 // MEMORY_TOWER", "ASCENT", SectorTheme.AmberTerminal, new[]
            {
                "##################################", // r=00
                "#....#...........................#", // r=01
                "#....#...........................#", // r=02
                "#....#...........................#", // r=03
                "#....#.......*...................#", // r=04
                "#....G......---...#..............#", // r=05
                "#....G............Z..............#", // r=06
                "#.E..G..R....P....Z..............#", // r=07
                "################..----...#----####", // r=08
                "#........................#....####", // r=09
                "#........................#.D*.####", // r=10
                "#........................#>...####", // r=11
                "#........................#...<####", // r=12
                "#.............................####", // r=13
                "#.............................####", // r=14
                "#.........K................B..####", // r=15
                "#.......#####.....MM....##########", // r=16
                "#................................#", // r=17
                "#................................#", // r=18
                "#................................#", // r=19
                "#.HHHH..---......................#", // r=20
                "#..VV............................#", // r=21
                "#................................#", // r=22
                "#.............................*..#", // r=23
                "#...K.........O..................#", // r=24
                "########..##########..----########", // r=25
                "#................................#", // r=26
                "#................................#", // r=27
                "#................................#", // r=28
                "#..S.........MM.........B........#", // r=29
                "##########^^^^^^^^^###############", // r=30
                "##################################"  // r=31
            }),

            // SECTOR 05: 60 x 18 — Crimson aerial dash matrix: 2-chain D -> MM + B under ceiling v + low rebound star -> 3-chain D through Z/z -> E
            new SectorDefinition("05_DASH_MATRIX", "SECTOR 05 // DASH_MATRIX", "AERIAL", SectorTheme.CrimsonAlert, new[]
            {
                "############################################################", // r=00
                "#..........................................................#", // r=01
                "#..........................................................#", // r=02
                "#..........................................................#", // r=03
                "#.................................######...................#", // r=04
                "#.................................vvvvvv...................#", // r=05
                "#...................................................z..*...#", // r=06
                "#............*.................................Z....z......#", // r=07
                "#..............................................Z....z.D....#", // r=08
                "#..............D...............................Z.D..z......#", // r=09
                "#...................................D.....K....Z....z..E...#", // r=10
                "#.........D..........K...........B....CC.####..Z....z.######", // r=11
                "#..S.............CC.#####...MM...#.......####..............#", // r=12
                "######..............#####...........*......................#", // r=13
                "######..............#####...........B......................#", // r=14
                "######..............#####...........#......................#", // r=15
                "######^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^#", // r=16
                "############################################################"  // r=17
            }),

            // SECTOR 06: 56 x 22 — Dual-channel Firewall Vault: central hub K, lower wing (N, O, P->G, *), upper wing (MM, Z/z, L, Q->X, *), bonus * -> E
            new SectorDefinition("06_FIREWALL_VAULT", "SECTOR 06 // FIREWALL_VAULT", "PUZZLE", SectorTheme.AmberTerminal, new[]
            {
                "########################################################", // r=00
                "#.........................................#...#........#", // r=01
                "#.........................................#...#........#", // r=02
                "#...........................*.............#...#........#", // r=03
                "#........................Z...z............#...#........#", // r=04
                "#........................Z...z............#...#........#", // r=05
                "#........................Z...z.....Q...L#.#...#........#", // r=06
                "#......####----##...MM....--...---#####...#...#...*....#", // r=07
                "#.........................................G...X..---...#", // r=08
                "#.........................................G...X........#", // r=09
                "#..S.......B....K.........................G...X...E....#", // r=10
                "####################N#####----#####----#################", // r=11
                "#.........................................#............#", // r=12
                "#.........................................#............#", // r=13
                "#....................................B....#............#", // r=14
                "#...................................----..#............#", // r=15
                "#........---..............................#............#", // r=16
                "#.....*...................................#............#", // r=17
                "#.................O.....^^^......P..B.....#............#", // r=18
                "###########################################............#", // r=19
                "###########################################............#", // r=20
                "########################################################"  // r=21
            }),

            // SECTOR 07: 38 x 32 — Gravity shaft descent (new clean flat ---- light bridges, real < spikes, HHHH/hhhh, D) & rebound climb (B, VV, >, L, *) -> E
            new SectorDefinition("07_GRAVITY_SHAFT", "SECTOR 07 // GRAVITY_SHAFT", "DESCENT", SectorTheme.CrimsonAlert, new[]
            {
                "######################################", // r=00
                "#...................#................#", // r=01
                "#...................#................#", // r=02
                "#...................#................#", // r=03
                "#...S...............#................#", // r=04
                "########............#................#", // r=05
                "#...................#.....*........E.#", // r=06
                "#...................#......###########", // r=07
                "#..HHHH.............#................#", // r=08
                "#...................#>...............#", // r=09
                "#.......----.......<#...............L#", // r=10
                "#..D................#..B.............#", // r=11
                "#..----........*....#.###----........#", // r=12
                "#......hhhh...---...#................#", // r=13
                "#...................#................#", // r=14
                "#..----............<#................#", // r=15
                "#...................#....B...........#", // r=16
                "#..D................######...........#", // r=17
                "#..----.............#................#", // r=18
                "#..HHHH.............#................#", // r=19
                "#...................#................#", // r=20
                "#.......----.......<#.......VV.......#", // r=21
                "#...................#................#", // r=22
                "#..D................#................#", // r=23
                "#..----.............#................#", // r=24
                "#.......................----.........#", // r=25
                "#.....*..............................#", // r=26
                "#....................................#", // r=27
                "#....................................#", // r=28
                "#....^^^^......K........B............#", // r=29
                "######################################", // r=30
                "######################################"  // r=31
            }),

            // SECTOR 08: 66 x 22 — Mainframe Core 3-segment finale: MM/U/CC/v -> dual-channel P->G + Q->X (O/B lower, VV/L upper) -> CC/B/D/Z/z sprint -> E
            new SectorDefinition("08_MAINFRAME_CORE", "SECTOR 08 // MAINFRAME_CORE", "FINALE", SectorTheme.CrimsonAlert, new[]
            {
                "##################################################################", // r=00
                "#.......................................#...#....................#", // r=01
                "#.......................................#...#....................#", // r=02
                "#.......................................#...#....................#", // r=03
                "#.......................................#...#....................#", // r=04
                "#..............................*........#...#....................#", // r=05
                "#.......................................#...#....................#", // r=06
                "#.................................Q....L#...#.............z......#", // r=07
                "#...........................#######.---.#...#.........Z...z.*....#", // r=08
                "#.......................................#...#.........Z...z......#", // r=09
                "#..............*.........VV.............G...X.........Z.D.z......#", // r=10
                "#............######.....................G...X.........Z...z...E..#", // r=11
                "#............vvvvv.......K..............G...X.K.....B.Z...z.######", // r=12
                "#....................---####........----########.CC.#............#", // r=13
                "#........---............................#........................#", // r=14
                "#.......................................#........................#", // r=15
                "#..S..................B.................#........................#", // r=16
                "######...MM.....CC..#####..B...O...P..B.#........................#", // r=17
                "######..............#####################........................#", // r=18
                "######......U.......#####################........................#", // r=19
                "######^^^^^^#^^^^^^^#####################^^^^^^^^^^^^^^^^^^^^^^^##", // r=20
                "##################################################################"  // r=21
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

            Transform solidTilesRoot = new GameObject("SolidTilesRoot").transform;
            solidTilesRoot.SetParent(_levelRoot, false);
            solidTilesRoot.gameObject.layer = _groundLayer;
            Rigidbody2D solidRb = solidTilesRoot.gameObject.AddComponent<Rigidbody2D>();
            solidRb.bodyType = RigidbodyType2D.Static;
            CompositeCollider2D solidComposite = solidTilesRoot.gameObject.AddComponent<CompositeCollider2D>();
            solidComposite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            solidComposite.generationType = CompositeCollider2D.GenerationType.Manual;
            solidComposite.vertexDistance = 0.0005f;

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
                            SpawnSolidTile(solidTilesRoot, pos, c, r, hasAbove);
                            break;
                        }
                        case '-':
                        {
                            int len = 0;
                            while (c + len < row.Length && row[c + len] == '-' && !consumed[r, c + len])
                            {
                                consumed[r, c + len] = true;
                                len++;
                            }
                            float centerX = c + (len - 1) * 0.5f;
                            SpawnOneWayPlatform(new Vector3(centerX, worldY, 0f), len);
                            break;
                        }
                        case 'M':
                        {
                            int len = 0;
                            while (c + len < row.Length && row[c + len] == 'M' && !consumed[r, c + len])
                            {
                                consumed[r, c + len] = true;
                                len++;
                            }
                            SpawnMovingPlatform(rows, r, c, worldY, len, horizontal: true);
                            break;
                        }
                        case 'V':
                        {
                            int len = 0;
                            while (c + len < row.Length && row[c + len] == 'V' && !consumed[r, c + len])
                            {
                                consumed[r, c + len] = true;
                                len++;
                            }
                            SpawnMovingPlatform(rows, r, c, worldY, len, horizontal: false);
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
                        case 'U':
                            SpawnTurret(pos, Vector2.up, (turretCounter++) * 0.65f);
                            break;
                        case 'N':
                            SpawnTurret(pos, Vector2.down, (turretCounter++) * 0.65f);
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

            solidComposite.GenerateGeometry();
            Physics2D.SyncTransforms();

            SectorStarCount = starCounter;

            // Build clean safety borders so player can never leave world bounds
            if (RetroCameraRig.Instance != null)
            {
                RetroCameraRig.Instance.SetLevelBounds(CurrentBounds);
            }

            FindAnyObjectByType<CodeParallaxBackground>()?.ApplyTheme(def.Theme);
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

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                if (_movingPlatforms[i] != null)
                    _movingPlatforms[i].ResetImmediate();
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
            _movingPlatforms.Clear();
            SectorStarCount = 0;

            if (_levelRoot != null)
            {
                _levelRoot.gameObject.SetActive(false);
                _levelRoot.SetParent(null, false);
                Destroy(_levelRoot.gameObject);
                _levelRoot = null;
            }
        }

        private void SpawnSolidTile(Transform solidTilesRoot, Vector3 pos, int c, int r, bool hasAbove)
        {
            GameObject go = new GameObject($"Tile_{c}_{r}");
            go.transform.SetParent(solidTilesRoot, false);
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
            col.compositeOperation = Collider2D.CompositeOperation.Merge;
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
            col.size = new Vector2(0.68f, 0.58f);
            col.offset = new Vector2(0f, -0.11f);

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

        private void SpawnOneWayPlatform(Vector3 centerPos, int len)
        {
            GameObject go = new GameObject(len > 1 ? $"OneWayPlatform_{len}" : "OneWayPlatform");
            go.transform.SetParent(_levelRoot, false);
            go.transform.localPosition = centerPos;
            go.layer = _groundLayer;

            Sprite tileSprite = _oneWayPlatformSprite != null ? _oneWayPlatformSprite : _solidTopSprite;
            float startX = -(len - 1) * 0.5f;
            for (int i = 0; i < len; i++)
            {
                GameObject tile = new GameObject($"Tile_{i}");
                tile.transform.SetParent(go.transform, false);
                tile.transform.localPosition = new Vector3(startX + i, 0f, 0f);
                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = tileSprite;
                sr.sortingOrder = 2;
            }

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(len, 0.30f);
            col.offset = new Vector2(0f, 0.35f);
            col.usedByEffector = true;

            PlatformEffector2D eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
            eff.useColliderMask = false;
        }

        private static bool IsMovingPlatformBlocker(string[] rows, int r, int c)
        {
            if (r < 0 || r >= rows.Length) return true;
            if (c < 0 || c >= rows[r].Length) return true;
            char ch = rows[r][c];
            return ch == '#' || ch == 'L' || ch == 'R' || ch == 'U' || ch == 'N' ||
                   ch == 'G' || ch == 'X' || ch == '^' || ch == 'v' || ch == '<' || ch == '>';
        }

        private void SpawnMovingPlatform(string[] rows, int r, int c, int worldY, int len, bool horizontal)
        {
            int minOffset = 0;
            int maxOffset = 0;
            if (horizontal)
            {
                for (int d = 1; d <= 4; d++)
                {
                    if (IsMovingPlatformBlocker(rows, r, c - d)) break;
                    minOffset = -d;
                }
                for (int d = 1; d <= 4; d++)
                {
                    if (IsMovingPlatformBlocker(rows, r, c + len - 1 + d)) break;
                    maxOffset = d;
                }
            }
            else
            {
                for (int d = 1; d <= 4; d++)
                {
                    bool blocked = false;
                    for (int i = 0; i < len; i++)
                    {
                        if (IsMovingPlatformBlocker(rows, r - d, c + i)) { blocked = true; break; }
                    }
                    if (blocked) break;
                    maxOffset = d; // row up = worldY + d
                }
                for (int d = 1; d <= 4; d++)
                {
                    bool blocked = false;
                    for (int i = 0; i < len; i++)
                    {
                        if (IsMovingPlatformBlocker(rows, r + d, c + i)) { blocked = true; break; }
                    }
                    if (blocked) break;
                    minOffset = -d; // row down = worldY - d
                }
            }

            float centerX = c + (len - 1) * 0.5f;
            Vector3 pointA = horizontal
                ? new Vector3(centerX + minOffset, worldY, 0f)
                : new Vector3(centerX, worldY + minOffset, 0f);
            Vector3 pointB = horizontal
                ? new Vector3(centerX + maxOffset, worldY, 0f)
                : new Vector3(centerX, worldY + maxOffset, 0f);

            GameObject go = new GameObject($"MovingPlatform_{(horizontal ? "H" : "V")}_{len}");
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = pointA;
            go.layer = _groundLayer;

            MovingPlatform mp = go.AddComponent<MovingPlatform>();
            mp.Configure(pointA, pointB, len, _movingPlatformSprite != null ? _movingPlatformSprite : _solidTopSprite, 2.6f);
            _movingPlatforms.Add(mp);
        }

        private void SpawnTurret(Vector3 pos, Vector2 fireDir, float phaseOffset)
        {
            string dirTag = fireDir.x < -0.5f ? "L" : (fireDir.x > 0.5f ? "R" : (fireDir.y > 0.5f ? "U" : "D"));
            GameObject go = new GameObject($"PulseTurret_{dirTag}");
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
            return ch == '#' || ch == 'L' || ch == 'R' || ch == 'U' || ch == 'N' || ch == 'G' || ch == 'X';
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
