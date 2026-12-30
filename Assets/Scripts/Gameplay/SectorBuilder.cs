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
        [SerializeField] private Sprite _playerSpawnSprite;
        [SerializeField] private Sprite _bossBody0Sprite;
        [SerializeField] private Sprite _bossTorso0Sprite;
        [SerializeField] private Sprite _bossTorso1Sprite;
        [SerializeField] private Sprite _bossTorsoPowerDownSprite;
        [SerializeField] private Sprite _bossTorsoDeadSprite;
        [SerializeField] private Sprite _bossSkullUpperSprite;
        [SerializeField] private Sprite _bossSkullPowerDownSprite;
        [SerializeField] private Sprite _bossSkullDeadSprite;
        [SerializeField] private Sprite _bossJawSprite;
        [SerializeField] private Sprite _bossJawDeadSprite;
        [SerializeField] private Sprite _bossArmUpperSprite;
        [SerializeField] private Sprite _bossArmForeSprite;
        [SerializeField] private Sprite _bossHandSprite;
        [SerializeField] private Sprite _glowCircleSprite;
        [SerializeField] private Sprite _powerBreakerOffSprite;
        [SerializeField] private Sprite _powerBreakerOnSprite;

        public Vector3 SpawnPosition { get; private set; }
        public Bounds CurrentBounds { get; private set; }
        public int SectorStarCount { get; private set; }
        public MainframeChaseBoss ActiveBoss { get; private set; }
        public IReadOnlyList<DashRefreshNode> DashNodes => _dashNodes;
        public int SectorCount
        {
            get
            {
                EnsureRepositoryLoaded();
                return SectorRepository.SectorCount;
            }
        }
        public string GetSectorTitle(int index) => GetStaticSectorTitle(index);
        public string GetSectorCode(int index) => GetStaticSectorCode(index);
        public string GetSectorTag(int index) => GetStaticSectorTag(index);
        public SectorTheme GetSectorTheme(int index) => GetStaticSectorTheme(index);

        public static void EnsureRepositoryLoaded()
        {
            SectorRepository.EnsureLoaded(DefaultSectors);
        }

        public static int TotalSectors
        {
            get
            {
                EnsureRepositoryLoaded();
                return SectorRepository.SectorCount;
            }
        }
        public static string GetStaticSectorCode(int index)
        {
            EnsureRepositoryLoaded();
            return SectorRepository.GetSector(index).CodeName;
        }
        public static string GetStaticSectorTitle(int index)
        {
            EnsureRepositoryLoaded();
            return SectorRepository.GetSector(index).DisplayTitle;
        }
        public static string GetStaticSectorTag(int index)
        {
            EnsureRepositoryLoaded();
            string tag = SectorRepository.GetSector(index).ArchetypeTag;
            switch (tag)
            {
                case "BOOT": return "教学";
                case "RUN": return "疾跑";
                case "GAUNTLET": return "试炼";
                case "ASCENT": return "攀升";
                case "AERIAL": return "滞空";
                case "PUZZLE": return "解谜";
                case "DESCENT": return "速降";
                case "CHASE": return "追逐";
                case "CUSTOM": return "自定义";
                default: return tag;
            }
        }
        public static SectorTheme GetStaticSectorTheme(int index)
        {
            EnsureRepositoryLoaded();
            return SectorRepository.GetSector(index).Theme;
        }

        public static string GetStaticSectorShortName(int index)
        {
            string code = GetStaticSectorCode(index);
            switch (code)
            {
                case "01_BOOT_SECTOR": return "引导扇区";
                case "02_STACK_OVERFLOW": return "堆栈溢出";
                case "03_KERNEL_PANIC": return "内核恐慌";
                case "04_MEMORY_TOWER": return "内存高塔";
                case "05_DASH_MATRIX": return "冲刺矩阵";
                case "06_FIREWALL_VAULT": return "防火墙金库";
                case "07_GRAVITY_SHAFT": return "重力竖井";
                case "08_MAINFRAME_CORE": return "主机核心";
            }
            if (!string.IsNullOrEmpty(code) && code.Length > 3 &&
                char.IsDigit(code[0]) && char.IsDigit(code[1]) && code[2] == '_')
            {
                return code.Substring(3);
            }
            return code;
        }

        private struct DestructibleSolidTile
        {
            public GameObject Go;
            public Vector3 Pos;
            public bool Destroyed;
        }

        private struct DestructibleProp
        {
            public GameObject Go;
            public Collider2D Col;
            public Vector3 Pos;
            public Color DebrisColor;
            public bool Destroyed;
        }

        private Transform _levelRoot;
        private CompositeCollider2D _solidComposite;
        private readonly List<DestructibleSolidTile> _destructibleSolids = new List<DestructibleSolidTile>();
        private readonly List<DestructibleProp> _destructibleProps = new List<DestructibleProp>();
        private readonly List<Vector3> _checkpointPositions = new List<Vector3>();
        private readonly List<BouncePad> _bouncePads = new List<BouncePad>();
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
        // '@' = Mainframe chase Boss spawn (turns ExitGate into PowerBreaker switch)
        // 'K' = Checkpoint (SAVE)
        // 'E' = Exit gate (RET 0;)
        // '.' = Empty air
        private static readonly SectorDefinition[] DefaultSectors =
        {
            // SECTOR 01: 78 x 16 — 01_BOOT_SECTOR (BOOT)
            new SectorDefinition("01_BOOT_SECTOR", "SECTOR 01 // BOOT_SECTOR", "BOOT", SectorTheme.PhosphorGreen, new[]
            {
                "##############################################################################", // r=00
                "#..................................#.........................................#", // r=01
                "#..................................#.........................................#", // r=02
                "#..................................#.........................................#", // r=03
                "#......................*..P........#.........................................#", // r=04
                "#......................#####---#####.............................*...........#", // r=05
                "#.......................---........G................Z..z.......----..........#", // r=06
                "#...........................---....G..Z..D..........Z..z.....................#", // r=07
                "#..........*...................K...G..Z.....K.......Z..z...............D...E.#", // r=08
                "#.................###.CCC.###########.Z..#################.....----CCC...#####", // r=09
                "#........-----............###########....#################...............#####", // r=10
                "#.........................###########....#################..B............#####", // r=11
                "#..S.............B........###########....#####################...........#####", // r=12
                "########......#######.....###########....#####################...........#####", // r=13
                "########^^^^^^#######^^^^^###########^^^^#####################^^^^^^^^^^^#####", // r=14
                "##############################################################################"  // r=15
            }),

            // SECTOR 02: 86 x 18 — 02_STACK_OVERFLOW (RUN)
            new SectorDefinition("02_STACK_OVERFLOW", "SECTOR 02 // STACK_OVERFLOW", "RUN", SectorTheme.PhosphorGreen, new[]
            {
                "######################################################################################", // r=00
                "#......................................#.............................................#", // r=01
                "#......................................#.............................................#", // r=02
                "#......................................#.............................................#", // r=03
                "#......................................G...Z..D..z.................*.......#.........#", // r=04
                "#......................................G...Z.....z...............######....#.........#", // r=05
                "#.............................K........G...Z.....z..K.................#....#....Z.z..#", // r=06
                "#.....................#....#######----####......########..............#....#....Z.z..#", // r=07
                "#.....................#....#............#.......########..............#....#...DZ.z.E#", // r=08
                "#................*....#....#............#.......########..............#....#....######", // r=09
                "#.....................#HHHH#..P...B.*..L#.......########..............#....#....######", // r=10
                "#...............---...#....##############.......########..............#....#....######", // r=11
                "#..........CCC........#....##############.......########.CC................#.B..######", // r=12
                "#..........................##############.......########............O......###########", // r=13
                "#..S...B.........O.........##############.......########.....###CC####################", // r=14
                "########......######.CC.#################.......########.....###..####################", // r=15
                "########^^^^^^######^^^^#################^^^^^^^########^^^^^###^^####################", // r=16
                "######################################################################################"  // r=17
            }),

            // SECTOR 03: 88 x 18 — 03_KERNEL_PANIC (GAUNTLET)
            new SectorDefinition("03_KERNEL_PANIC", "SECTOR 03 // KERNEL_PANIC", "GAUNTLET", SectorTheme.PhosphorGreen, new[]
            {
                "########################################################################################", // r=00
                "#...............................................#........vvvvvv...N....................#", // r=01
                "#...............................................#......................................#", // r=02
                "#...............................................#......................................#", // r=03
                "#...............................................#.K....................................#", // r=04
                "#...............................................######.................*...............#", // r=05
                "#..........................................P...L#.........MMM..........................#", // r=06
                "#..................#####.......#############---##...............####..MMM..............#", // r=07
                "#..................vvvvv.......vvvvv..vvvvv.....G......CC..............................#", // r=08
                "#...........................................---.G......................................#", // r=09
                "#....................*..........................G..........................D.....Z.z...#", // r=10
                "#...................---..........---...D...######.CC.............................Z.z...#", // r=11
                "#................I................*.............#............................O...Z.z.E.#", // r=12
                "#..S.........................K..................#..........................#############", // r=13
                "######...MMM........MMM....#####^^^^^BB^^.^######..........................#############", // r=14
                "######.....................##############U#######..........................#############", // r=15
                "######^^^^^^^^^^^^^^^^^^^^^######################^^^^^^^^^^^^^^^^^^^^^^^^^^#############", // r=16
                "########################################################################################"  // r=17
            }),

            // SECTOR 04: 34 x 44 — 04_MEMORY_TOWER (ASCENT)
            new SectorDefinition("04_MEMORY_TOWER", "SECTOR 04 // MEMORY_TOWER", "ASCENT", SectorTheme.AmberTerminal, new[]
            {
                "##################################", // r=00
                "#.....#..........................#", // r=01
                "#.....#..........*...............#", // r=02
                "#.....X.....D....D....D..........#", // r=03
                "#.....X..........................#", // r=04
                "#.E...X...^^^^^^^^^^^^^^.........#", // r=05
                "#############################----#", // r=06
                "#................................#", // r=07
                "#...........................--...#", // r=08
                "#................................#", // r=09
                "#.............MM.................#", // r=10
                "#......HHH.^^^^^^^^^...O...Q...B.#", // r=11
                "#----#############################", // r=12
                "#....#...........................#", // r=13
                "#....#...........................#", // r=14
                "#B...#...........................#", // r=15
                "#---.#...........................#", // r=16
                "#....G......---...#..............#", // r=17
                "#....G............Z..............#", // r=18
                "#.K.BG..R....P....Z..............#", // r=19
                "################..----...#----##.#", // r=20
                "#........................#....##-#", // r=21
                "#........................#.D*.##.#", // r=22
                "#........................#....##-#", // r=23
                "#........................#...<##.#", // r=24
                "#.............................##-#", // r=25
                "#................................#", // r=26
                "#.........K................B...###", // r=27
                "#.......#####.....MM....##.#######", // r=28
                "#................................#", // r=29
                "#........*.......................#", // r=30
                "#................................#", // r=31
                "#.HHHH..---......................#", // r=32
                "#..VV............................#", // r=33
                "#................................#", // r=34
                "#................................#", // r=35
                "#..............O.................#", // r=36
                "#......####..CCCCCC..............#", // r=37
                "#.....................-----#######", // r=38
                "#................................#", // r=39
                "#................................#", // r=40
                "#..S.........MM.........B........#", // r=41
                "##########^^^^^^^^^###############", // r=42
                "##################################"  // r=43
            }),

            // SECTOR 05: 92 x 18 — 05_DASH_MATRIX (AERIAL)
            new SectorDefinition("05_DASH_MATRIX", "SECTOR 05 // DASH_MATRIX", "AERIAL", SectorTheme.CrimsonAlert, new[]
            {
                "############################################################################################", // r=00
                "#..........................................................................................#", // r=01
                "#..........................................................................................#", // r=02
                "#..........................................................................................#", // r=03
                "#.................................######...................................................#", // r=04
                "#.................................vvvvvv..................................*................#", // r=05
                "#...................................................z....................---...............#", // r=06
                "#............*.................................Z....z..................D.....D..Z...z......#", // r=07
                "#..............................................Z....z.D.......HHH...............Z...z......#", // r=08
                "#..............D...............................Z.D..z............D..............Z.D.z.D....#", // r=09
                "#...................................D.....K....Z....z..K.....D................D.Z...z....E.#", // r=10
                "#.........D..........K...........B....CC.####..Z....z.#####.........CC..........Z...z..#####", // r=11
                "#..S.............CC.#####...MM...#.......####.........#####................CC...Z...z..#####", // r=12
                "######..............#####...........*....####.........#####.............B..............#####", // r=13
                "######..............#####...........B....####.........#####........hhhh###.............#####", // r=14
                "######..............#####...........#....####.........#####............###.............#####", // r=15
                "######^^^^^^^^^^^^^^#####^^^^^^^^^^^#^^^^####^^^^^^^^^#####^^^^^^^^^^^^###^^^^^^^^^^^^^#####", // r=16
                "############################################################################################"  // r=17
            }),

            // SECTOR 06: 84 x 22 — 06_FIREWALL_VAULT (PUZZLE)
            new SectorDefinition("06_FIREWALL_VAULT", "SECTOR 06 // FIREWALL_VAULT", "PUZZLE", SectorTheme.AmberTerminal, new[]
            {
                "####################################################################################", // r=00
                "#.........................................#...#..............................#.....#", // r=01
                "#.........................................#...#..................N...........#.....#", // r=02
                "#...........................*.............#...#..............................#.....#", // r=03
                "#........................Z...z............#...#................Z.....z.......#.....#", // r=04
                "#........................Z...z............#...#................Z.....z.......#.....#", // r=05
                "#........................Z...z.....Q...L#.#...#................Z..*..z.......###...#", // r=06
                "#......####----##..CCCC...---.----#####...#...#................Z.....z.......Z.z...#", // r=07
                "#.........................................G...X..---........####----######...Z.z...#", // r=08
                "#.........................................G...X..............................Z.z...#", // r=09
                "#..S.......B....K.........................G...X...K....................O...D.Z.z.E.#", // r=10
                "####################N#####----#####----################.....CCC####CCC#####.########", // r=11
                "#.........................................#############..VV.................########", // r=12
                "#.........................................#############.....................########", // r=13
                "#....................................B....#############.....................########", // r=14
                "#.........*.....D.....D.....D.......----..#############.....................########", // r=15
                "#........---..............................#############.....................########", // r=16
                "#.........................................#############.....................########", // r=17
                "#...............^^^^^^^^^^^^^^^..P..B.....#############^^^^^^^^^^^^^^^^^^^^^########", // r=18
                "####################################################################################", // r=19
                "####################################################################################", // r=20
                "####################################################################################"  // r=21
            }),

            // SECTOR 07: 38 x 46 — 07_GRAVITY_SHAFT (DESCENT)
            new SectorDefinition("07_GRAVITY_SHAFT", "SECTOR 07 // GRAVITY_SHAFT", "DESCENT", SectorTheme.CrimsonAlert, new[]
            {
                "######################################", // r=00
                "#...................#.........*......#", // r=01
                "#...................#................#", // r=02
                "#...................#......D.........#", // r=03
                "#...S...............#................#", // r=04
                "########-----########................#", // r=05
                "########.....########..............E.#", // r=06
                "########.....########......###########", // r=07
                "########.....########................#", // r=08
                "########-----########>...............#", // r=09
                "########.....########................#", // r=10
                "########HHHHH########..B............L#", // r=11
                "########.....########.###----........#", // r=12
                "########.....########.vvv............#", // r=13
                "########-----########.....D..........#", // r=14
                "########.....########................#", // r=15
                "########.....########.....B..........#", // r=16
                "########HHHHH#......#######..........#", // r=17
                "########.....#......#................#", // r=18
                "########.....#......#...............L#", // r=19
                "########CCCCC#......#................#", // r=20
                "########.....#.*....#.......VV.......#", // r=21
                "########.....#......#................#", // r=22
                "########HHHHH#------#................#", // r=23
                "########.....#............D..........#", // r=24
                "########.....#........K..............#", // r=25
                "########CCCCC#...D...###----.........#", // r=26
                "########.....#......#................#", // r=27
                "########hhhhh#......#................#", // r=28
                "########.....#......#................#", // r=29
                "########-----#......#.*.B............#", // r=30
                "########....<#......#.####...........#", // r=31
                "########..D..#......#................#", // r=32
                "########.....#......#................#", // r=33
                "########>....#......#................#", // r=34
                "########-----#......#................#", // r=35
                "########.....#......#........VV......#", // r=36
                "########HHHHH#......#................#", // r=37
                "########.....#......#...............L#", // r=38
                "########CCCCC#......#...----.........#", // r=39
                "########.............................#", // r=40
                "########.............................#", // r=41
                "########.............................#", // r=42
                "########^^^^^...K........B...........#", // r=43
                "######################################", // r=44
                "######################################"  // r=45
            }),

            // SECTOR 08: 160 x 18 — 08_MAINFRAME_CORE (CHASE)
            new SectorDefinition("08_MAINFRAME_CORE", "SECTOR 08 // MAINFRAME_CORE", "CHASE", SectorTheme.CrimsonAlert, new[]
            {
                "################################################################################################################################################################", // r=00
                "#....................##...........##...............##........##......................##.........###.............##............##............##.................#", // r=01
                "#....................##...........##...............##........##......................##.........................##............##............##.................#", // r=02
                "#....................##...........##...............##........##......................##.........................##............##............##.................#", // r=03
                "#....................##...........##...............##........##.................................................##............##............##.................#", // r=04
                "#....................##.........................................................................................##............##...............................#", // r=05
                "#..............................................................................................................................................................#", // r=06
                "#................................................................................................................................*.............................#", // r=07
                "#.................................*.................................................----.......................................................................#", // r=08
                "#.....................................................*......................................................D..................D..............................#", // r=09
                "#.........................................................................................D..........................Z.........................................#", // r=10
                "#...............................######..............D..............Z....K........B...D...............................Z.....................D...................#", // r=11
                "#..........................................K...............^...B...Z.######.CCC.###.....CC..........K....B...........Z.......B....B.......................E....#", // r=12
                "#........................................#####..CC......#########..Z.######.....###.........###############.......######CCC####..###.###CC..####################", // r=13
                "#....@.........S.............B...^^...B..#####..........#########..Z.######.....###.........###############.......######...####..###.###....####################", // r=14
                "#####################.CC.#####################..........#########....######.....###.........###############.......######...####..###.###....####################", // r=15
                "#####################^^^^#####################^^^^^^^^^^#########^^^^######^^^^^###^^^^^^^^^###############^^^^^^^######^^^####^^###^###^^^^####################", // r=16
                "################################################################################################################################################################"  // r=17
            })
        };

        private void Awake()
        {
            _groundLayer = LayerMask.NameToLayer("Ground");
            if (_groundLayer < 0) _groundLayer = 0;
            _hazardLayer = LayerMask.NameToLayer("Hazard");
            if (_hazardLayer < 0) _hazardLayer = 0;
            EnsureRepositoryLoaded();
        }

        public Sprite GetSolidSpriteForCell(int c, int r, bool hasAbove)
        {
            if (!hasAbove && _solidTopSprite != null)
                return _solidTopSprite;

            int hash = (c * 73 + r * 139) & 7;
            if (hash == 0 && _codeBlockASprite != null) return _codeBlockASprite;
            if (hash == 3 && _codeBlockBSprite != null) return _codeBlockBSprite;
            return _solidBodySprite;
        }

        public bool TryGetTileVisual(char ch, out Sprite sprite, out Color tint, out float rotationDeg)
        {
            sprite = null;
            tint = Color.white;
            rotationDeg = 0f;

            switch (ch)
            {
                case '#':
                    sprite = _solidTopSprite;
                    return sprite != null;
                case '-':
                    sprite = _oneWayPlatformSprite != null ? _oneWayPlatformSprite : _solidTopSprite;
                    return sprite != null;
                case 'M':
                    sprite = _movingPlatformSprite != null ? _movingPlatformSprite : _solidTopSprite;
                    return sprite != null;
                case 'V':
                    sprite = _movingPlatformSprite != null ? _movingPlatformSprite : _solidTopSprite;
                    tint = RetroPalette.AmberBright;
                    return sprite != null;
                case 'C':
                    sprite = _crumbleSprite;
                    return sprite != null;
                case 'B':
                    sprite = _bounceIdleSprite;
                    return sprite != null;
                case 'D':
                    sprite = _dashNodeSprite;
                    return sprite != null;
                case '^':
                    sprite = _spikeUpSprite;
                    rotationDeg = 0f;
                    return sprite != null;
                case 'v':
                    sprite = _spikeUpSprite;
                    rotationDeg = 180f;
                    return sprite != null;
                case '<':
                    sprite = _spikeUpSprite;
                    rotationDeg = 90f;
                    return sprite != null;
                case '>':
                    sprite = _spikeUpSprite;
                    rotationDeg = -90f;
                    return sprite != null;
                case 'Z':
                    sprite = _lightningBeam0Sprite;
                    tint = RetroPalette.CrimsonHazard;
                    rotationDeg = 0f;
                    return sprite != null;
                case 'z':
                    sprite = _lightningBeam0Sprite;
                    tint = RetroPalette.AmberAccent;
                    rotationDeg = 0f;
                    return sprite != null;
                case 'H':
                    sprite = _lightningBeam0Sprite;
                    tint = RetroPalette.CrimsonHazard;
                    rotationDeg = 90f;
                    return sprite != null;
                case 'h':
                    sprite = _lightningBeam0Sprite;
                    tint = RetroPalette.AmberAccent;
                    rotationDeg = 90f;
                    return sprite != null;
                case 'L':
                    sprite = _turretSprite;
                    rotationDeg = 180f;
                    return sprite != null;
                case 'R':
                    sprite = _turretSprite;
                    rotationDeg = 0f;
                    return sprite != null;
                case 'U':
                    sprite = _turretSprite;
                    rotationDeg = 90f;
                    return sprite != null;
                case 'N':
                    sprite = _turretSprite;
                    rotationDeg = -90f;
                    return sprite != null;
                case 'O':
                    sprite = _patrolSawSprite;
                    return sprite != null;
                case 'I':
                    sprite = _patrolSawSprite;
                    tint = RetroPalette.AmberBright;
                    return sprite != null;
                case 'G':
                    sprite = _securityDoorSprite;
                    tint = RetroPalette.AmberAccent;
                    return sprite != null;
                case 'X':
                    sprite = _securityDoorSprite;
                    tint = RetroPalette.CrimsonHazard;
                    return sprite != null;
                case 'P':
                    sprite = _doorSwitchOffSprite;
                    tint = RetroPalette.AmberAccent;
                    return sprite != null;
                case 'Q':
                    sprite = _doorSwitchOffSprite;
                    tint = RetroPalette.CrimsonHazard;
                    return sprite != null;
                case '*':
                    sprite = _starSprite;
                    return sprite != null;
                case 'S':
                    sprite = _playerSpawnSprite;
                    return sprite != null;
                case '@':
                    sprite = _bossBody0Sprite;
                    return sprite != null;
                case 'K':
                    sprite = _checkpointOnSprite != null ? _checkpointOnSprite : _checkpointOffSprite;
                    return sprite != null;
                case 'E':
                    sprite = _exitGateSprite;
                    return sprite != null;
                default:
                    return false;
            }
        }

        public void ClearLevel()
        {
            ClearCurrentLevel();
        }

        public void LoadSector(int index)
        {
            EnsureRepositoryLoaded();
            index = Mathf.Clamp(index, 0, Mathf.Max(0, SectorRepository.SectorCount - 1));
            LoadSector(SectorRepository.GetSector(index), index);
        }

        public void LoadSector(SectorDefinition def, int displayIndex = 0)
        {
            ClearCurrentLevel();

            string[] rawRows = def.Rows;
            int height = (rawRows != null && rawRows.Length > 0) ? rawRows.Length : 1;
            int width = 1;
            if (rawRows != null)
            {
                for (int r = 0; r < rawRows.Length; r++)
                {
                    int len = rawRows[r] != null ? rawRows[r].Length : 0;
                    if (len > width) width = len;
                }
            }

            string[] rows = new string[height];
            for (int r = 0; r < height; r++)
            {
                string src = (rawRows != null && r < rawRows.Length && rawRows[r] != null) ? rawRows[r] : string.Empty;
                rows[r] = src.Length < width ? src.PadRight(width, '.') : src;
            }

            string code = string.IsNullOrEmpty(def.CodeName) ? "SECTOR" : def.CodeName;
            _levelRoot = new GameObject($"Sector_{displayIndex + 1}_{code}").transform;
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
            _solidComposite = solidComposite;

            bool[,] consumed = new bool[height, width];
            int starCounter = 0;
            int turretCounter = 0;
            bool hasBossSpawn = false;
            Vector3 bossSpawnPos = Vector3.zero;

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
                            bool isOuterBorder = (r == 0 || r == height - 1 || c == 0 || c == width - 1);
                            SpawnSolidTile(solidTilesRoot, pos, c, r, hasAbove, !isOuterBorder);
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
                        case '@':
                            hasBossSpawn = true;
                            bossSpawnPos = pos;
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

            if (hasBossSpawn)
            {
                float sanctuaryProtectX = CurrentBounds.max.x - 10f;
                if (_exits.Count > 0)
                {
                    float rightmostExitX = float.MinValue;
                    for (int i = 0; i < _exits.Count; i++)
                    {
                        if (_exits[i] != null && _exits[i].transform.position.x > rightmostExitX)
                            rightmostExitX = _exits[i].transform.position.x;
                    }
                    if (rightmostExitX > float.MinValue)
                        sanctuaryProtectX = rightmostExitX - 14.5f;
                }

                Transform playerTransform = FindAnyObjectByType<RetroPlayerController>()?.transform;
                GameObject bossGo = new GameObject("MainframeChaseBoss");
                bossGo.transform.SetParent(_levelRoot, false);
                MainframeChaseBoss boss = bossGo.AddComponent<MainframeChaseBoss>();
                BossSpriteSet bossSprites = new BossSpriteSet
                {
                    Torso0 = _bossTorso0Sprite,
                    Torso1 = _bossTorso1Sprite,
                    TorsoPowerDown = _bossTorsoPowerDownSprite,
                    TorsoDead = _bossTorsoDeadSprite,
                    SkullUpper = _bossSkullUpperSprite,
                    SkullPowerDown = _bossSkullPowerDownSprite,
                    SkullDead = _bossSkullDeadSprite,
                    Jaw = _bossJawSprite,
                    JawDead = _bossJawDeadSprite,
                    ArmUpper = _bossArmUpperSprite,
                    ArmFore = _bossArmForeSprite,
                    Hand = _bossHandSprite,
                    Glow = _glowCircleSprite
                };
                boss.Configure(
                    bossSpawnPos,
                    SpawnPosition.x,
                    CurrentBounds,
                    playerTransform,
                    _groundLayer,
                    _hazardLayer,
                    bossSprites,
                    this,
                    sanctuaryProtectX);
                ActiveBoss = boss;

                for (int i = 0; i < _exits.Count; i++)
                {
                    if (_exits[i] != null)
                        _exits[i].ConfigureAsPowerBreaker(_powerBreakerOffSprite, _powerBreakerOnSprite);
                }
            }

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

        private bool IsProtectedByCheckpoint(Vector3 pos)
        {
            for (int ci = 0; ci < _checkpointPositions.Count; ci++)
            {
                Vector3 cpPos = _checkpointPositions[ci];
                if (Mathf.Abs(pos.x - cpPos.x) <= 1.6f && pos.y <= cpPos.y + 0.5f)
                    return true;
            }
            return false;
        }

        public int CrushTerrainInRect(Bounds crushBounds, float protectMinX)
        {
            int crushedCount = 0;
            bool anySolidCrushed = false;

            for (int i = 0; i < _destructibleSolids.Count; i++)
            {
                DestructibleSolidTile tile = _destructibleSolids[i];
                if (tile.Destroyed || tile.Go == null) continue;
                if (tile.Pos.x >= protectMinX) continue;
                if (!crushBounds.Contains(new Vector3(tile.Pos.x, tile.Pos.y, 0f))) continue;

                if (IsProtectedByCheckpoint(tile.Pos)) continue;

                tile.Go.SetActive(false);
                tile.Destroyed = true;
                _destructibleSolids[i] = tile;
                RetroVfxManager.Instance?.PlayMapCrushBurst(tile.Pos, RetroPalette.PhosphorMain);
                crushedCount++;
                anySolidCrushed = true;
            }

            for (int i = 0; i < _destructibleProps.Count; i++)
            {
                DestructibleProp prop = _destructibleProps[i];
                if (prop.Destroyed || prop.Go == null) continue;
                Vector3 curPos = prop.Go.transform.position;
                if (prop.Col != null)
                {
                    Bounds b = prop.Col.bounds;
                    if (b.max.x >= protectMinX || prop.Pos.x >= protectMinX) continue;
                    if (!crushBounds.Intersects(b)) continue;
                }
                else
                {
                    if (curPos.x >= protectMinX || prop.Pos.x >= protectMinX) continue;
                    if (!crushBounds.Contains(new Vector3(curPos.x, curPos.y, 0f))) continue;
                }

                if (prop.Go.layer == _groundLayer &&
                    (IsProtectedByCheckpoint(prop.Pos) ||
                     (prop.Col != null && IsProtectedByCheckpoint(prop.Col.bounds.center))))
                {
                    continue;
                }

                prop.Go.SetActive(false);
                prop.Destroyed = true;
                _destructibleProps[i] = prop;
                RetroVfxManager.Instance?.PlayMapCrushBurst(curPos, prop.DebrisColor);
                crushedCount++;
            }

            if (anySolidCrushed && _solidComposite != null)
            {
                _solidComposite.GenerateGeometry();
                Physics2D.SyncTransforms();
            }

            return crushedCount;
        }

        public void ResetDynamicObjects(Vector3? respawnPos = null)
        {
            bool anySolidRestored = false;
            for (int i = 0; i < _destructibleSolids.Count; i++)
            {
                DestructibleSolidTile tile = _destructibleSolids[i];
                if (!tile.Destroyed) continue;
                if (tile.Go != null) tile.Go.SetActive(true);
                tile.Destroyed = false;
                _destructibleSolids[i] = tile;
                anySolidRestored = true;
            }

            for (int i = 0; i < _destructibleProps.Count; i++)
            {
                DestructibleProp prop = _destructibleProps[i];
                if (!prop.Destroyed) continue;
                if (prop.Go != null) prop.Go.SetActive(true);
                prop.Destroyed = false;
                _destructibleProps[i] = prop;
            }

            if (anySolidRestored && _solidComposite != null)
            {
                _solidComposite.GenerateGeometry();
                Physics2D.SyncTransforms();
            }

            if (ActiveBoss != null)
            {
                ActiveBoss.ResetForCheckpoint(respawnPos ?? SpawnPosition);
            }

            for (int i = 0; i < _crumblePlatforms.Count; i++)
            {
                if (_crumblePlatforms[i] != null)
                    _crumblePlatforms[i].ResetImmediate();
            }

            for (int i = 0; i < _bouncePads.Count; i++)
            {
                if (_bouncePads[i] != null)
                    _bouncePads[i].ResetImmediate();
            }

            for (int i = 0; i < _dashNodes.Count; i++)
            {
                if (_dashNodes[i] != null)
                    _dashNodes[i].ResetImmediate();
            }

            bool bossDefeatedOrStopping = ActiveBoss != null &&
                (ActiveBoss.State == BossState.Offline || ActiveBoss.State == BossState.PoweringDown);
            if (!bossDefeatedOrStopping)
            {
                for (int i = 0; i < _exits.Count; i++)
                {
                    if (_exits[i] != null)
                        _exits[i].ResetGate();
                }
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
            _destructibleSolids.Clear();
            _destructibleProps.Clear();
            _checkpointPositions.Clear();
            _bouncePads.Clear();
            _solidComposite = null;
            _crumblePlatforms.Clear();
            _dashNodes.Clear();
            _exits.Clear();
            _turrets.Clear();
            _lightningGates.Clear();
            _patrolSaws.Clear();
            _securityDoors.Clear();
            _movingPlatforms.Clear();
            ActiveBoss = null;
            SectorStarCount = 0;

            if (_levelRoot != null)
            {
                _levelRoot.gameObject.SetActive(false);
                _levelRoot.SetParent(null, false);
                Destroy(_levelRoot.gameObject);
                _levelRoot = null;
            }
        }

        private void SpawnSolidTile(Transform solidTilesRoot, Vector3 pos, int c, int r, bool hasAbove, bool destructible)
        {
            GameObject go = new GameObject($"Tile_{c}_{r}");
            go.transform.SetParent(solidTilesRoot, false);
            go.transform.localPosition = pos;
            go.layer = _groundLayer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetSolidSpriteForCell(c, r, hasAbove);
            sr.sortingOrder = 0;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.compositeOperation = Collider2D.CompositeOperation.Merge;

            if (destructible)
            {
                _destructibleSolids.Add(new DestructibleSolidTile
                {
                    Go = go,
                    Pos = pos,
                    Destroyed = false
                });
            }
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
            _bouncePads.Add(bp);
            RegisterDestructibleProp(go, pos, RetroPalette.AmberAccent);
        }

        private void RegisterDestructibleProp(GameObject go, Vector3 pos, Color debrisColor)
        {
            _destructibleProps.Add(new DestructibleProp
            {
                Go = go,
                Col = go != null ? go.GetComponent<Collider2D>() : null,
                Pos = pos,
                DebrisColor = debrisColor,
                Destroyed = false
            });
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
            RegisterDestructibleProp(go, pos, RetroPalette.AmberBright);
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
            RegisterDestructibleProp(go, pos, RetroPalette.CrimsonHazard);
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
            _checkpointPositions.Add(pos);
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
            RegisterDestructibleProp(go, centerPos, RetroPalette.PhosphorMain);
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
            RegisterDestructibleProp(go, centerPos, phaseB ? RetroPalette.AmberAccent : RetroPalette.CrimsonHazard);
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
            RegisterDestructibleProp(go, pointA, RetroPalette.CrimsonHazard);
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
