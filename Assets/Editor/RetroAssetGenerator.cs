using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Phosphor94.Editor
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class RetroAssetGenerator
    {
        public const string ArtRoot = "Assets/Art";
        public const string SpritesDir = "Assets/Art/Sprites";
        public const string FontsDir = "Assets/Art/Fonts";

        // Exact shared 1920x1080 full-screen 3D CRTBezel cutout geometry (exact 16:9 integer 2x of 768x432 RT!)
        public const int BezelWidth = 1920;
        public const int BezelHeight = 1080;
        public const int CutoutWidth = 1536;
        public const int CutoutHeight = 864;
        public const int CutoutCenterOffsetY = 24; // cutX: 192..1728 (192px sides), cutY: 132..996 (84px top, 132px chin)

        public const int RenderTexWidth = 768;
        public const int RenderTexHeight = 432;

        public const string BezelPath = "Assets/Art/CRTBezel.png";
        public const string RenderTexPath = "Assets/Art/CRT_RenderTexture.renderTexture";
        public const string CrtMatPath = "Assets/Art/CRTMonitorScreen.mat";
        public const string TiledMatPath = "Assets/Art/TiledUnlit.mat";
        public const string FontPngPath = "Assets/Art/Fonts/DosFont8x8.png";
        public const string FontMatPath = "Assets/Art/Fonts/DosFont8x8.mat";
        public const string FontAssetPath = "Assets/Art/Fonts/DosFont8x8.fontsettings";

        [MenuItem("Phosphor94/Generate All Retro Assets")]
        public static void GenerateAllAssets()
        {
            EnsureDir(ArtRoot);
            EnsureDir(SpritesDir);
            EnsureDir(FontsDir);

            GenerateDosFont8x8();
            GeneratePlayerSprites();
            GenerateTileAndPropSprites();
            GenerateUiIconSprites();
            GenerateParticleSprites();
            GenerateParallaxTextures();
            GenerateWhiteSquare();
            GenerateGlowCircle();
            GenerateCrtBezel();
            GenerateCrtRenderTargetAndMaterial();
            GenerateTiledUnlitMaterial();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Debug.Log("[Phosphor94] All retro pixel sprites, DOS font, CRT bezel, RenderTexture, and material generated.");
        }

        private static void EnsureDir(string assetDir)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), assetDir.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(full))
                Directory.CreateDirectory(full);
        }

        private static void SavePngAndConfigure(
            Texture2D tex,
            string assetPath,
            bool isSprite,
            float ppu = 16f,
            Vector2? pivot = null,
            TextureWrapMode wrapMode = TextureWrapMode.Clamp)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), assetPath.Replace('/', Path.DirectorySeparatorChar));
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(full, png);
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;

            ti.textureType = isSprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.wrapMode = wrapMode;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = Mathf.Max(256, 2048);

            if (isSprite)
            {
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = ppu;
                TextureImporterSettings tis = new TextureImporterSettings();
                ti.ReadTextureSettings(tis);
                tis.spriteAlignment = (int)SpriteAlignment.Custom;
                tis.spritePivot = pivot ?? new Vector2(0.5f, 0.5f);
                ti.SetTextureSettings(tis);
            }

            ti.SaveAndReimport();
        }

        private static Texture2D CreateBlank(int w, int h, Color fill)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color[] cols = new Color[w * h];
            for (int i = 0; i < cols.Length; i++) cols[i] = fill;
            tex.SetPixels(cols);
            return tex;
        }

        // Helper: top-down coordinates (y=0 is top of sprite!)
        private static void SetPx(Texture2D tex, int x, int yTop, Color c)
        {
            int y = tex.height - 1 - yTop;
            if (x < 0 || x >= tex.width || y < 0 || y >= tex.height) return;
            tex.SetPixel(x, y, c);
        }

        private static void FillRect(Texture2D tex, int x, int yTop, int w, int h, Color c)
        {
            for (int dy = 0; dy < h; dy++)
                for (int dx = 0; dx < w; dx++)
                    SetPx(tex, x + dx, yTop + dy, c);
        }

        private static void DrawRectOutline(Texture2D tex, int x, int yTop, int w, int h, Color c)
        {
            for (int dx = 0; dx < w; dx++)
            {
                SetPx(tex, x + dx, yTop, c);
                SetPx(tex, x + dx, yTop + h - 1, c);
            }
            for (int dy = 0; dy < h; dy++)
            {
                SetPx(tex, x, yTop + dy, c);
                SetPx(tex, x + w - 1, yTop + dy, c);
            }
        }

        // ============================================================
        // 1. 8x8 IBM DOS BITMAP FONT (ASCII 32..126, crisp 5x7 glyphs)
        // ============================================================
        private static void GenerateDosFont8x8()
        {
            const int cols = 16;
            const int rows = 8;
            const int cell = 8;
            const int texW = cols * cell; // 128
            const int texH = rows * cell; // 64

            Texture2D tex = CreateBlank(texW, texH, new Color(1f, 1f, 1f, 0f));

            for (int code = 32; code <= 126; code++)
            {
                int idx = code - 32;
                int cx = (idx % cols) * cell;
                int cy = (idx / cols) * cell;

                string[] glyph = GetGlyph5x7((char)code);
                for (int gy = 0; gy < 7; gy++)
                {
                    string rowStr = glyph[gy];
                    for (int gx = 0; gx < 5; gx++)
                    {
                        if (gx < rowStr.Length && rowStr[gx] == '#')
                        {
                            // Centered nicely inside 8x8 cell (offset x=+1, y=+0)
                            SetPx(tex, cx + 1 + gx, cy + gy, Color.white);
                        }
                    }
                }
            }
            tex.Apply();

            SavePngAndConfigure(tex, FontPngPath, false, 16f, null, TextureWrapMode.Clamp);
            Texture2D fontTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FontPngPath);
            if (fontTex != null)
            {
                TextureImporter ti = AssetImporter.GetAtPath(FontPngPath) as TextureImporter;
                if (ti != null)
                {
                    ti.sRGBTexture = false;
                    ti.SaveAndReimport();
                }
                fontTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FontPngPath);
            }

            // Font material
            Shader uiFontShader = Shader.Find("GUI/Text Shader");
            if (uiFontShader == null) uiFontShader = Shader.Find("UI/Default");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(FontMatPath);
            if (mat == null)
            {
                mat = new Material(uiFontShader);
                AssetDatabase.CreateAsset(mat, FontMatPath);
            }
            else
            {
                mat.shader = uiFontShader;
            }
            mat.mainTexture = fontTex;
            mat.color = Color.white;
            EditorUtility.SetDirty(mat);

            // Font asset
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontAssetPath);
            if (font == null)
            {
                font = new Font("DosFont8x8");
                AssetDatabase.CreateAsset(font, FontAssetPath);
            }
            font.material = mat;

            List<CharacterInfo> chars = new List<CharacterInfo>(96);
            for (int code = 32; code <= 126; code++)
            {
                int idx = code - 32;
                int cCol = idx % cols;
                int cRow = idx / cols;

                float u0 = (cCol * cell) / (float)texW;
                float u1 = ((cCol + 1) * cell) / (float)texW;
                // Unity bottom-up V
                float vTop = 1f - (cRow * cell) / (float)texH;
                float vBottom = 1f - ((cRow + 1) * cell) / (float)texH;

                CharacterInfo ci = new CharacterInfo
                {
                    index = code,
                    advance = 8,
                    minX = 0,
                    maxX = 8,
                    minY = -1,
                    maxY = 7,
                    uvBottomLeft = new Vector2(u0, vBottom),
                    uvBottomRight = new Vector2(u1, vBottom),
                    uvTopLeft = new Vector2(u0, vTop),
                    uvTopRight = new Vector2(u1, vTop)
                };
                chars.Add(ci);
            }
            font.characterInfo = chars.ToArray();

            SerializedObject so = new SerializedObject(font);
            SerializedProperty lsProp = so.FindProperty("m_LineSpacing");
            if (lsProp != null) lsProp.floatValue = 10f;
            SerializedProperty fsProp = so.FindProperty("m_FontSize");
            if (fsProp != null) fsProp.floatValue = 8f;
            SerializedProperty ascentProp = so.FindProperty("m_Ascent");
            if (ascentProp != null) ascentProp.floatValue = 7f;
            SerializedProperty descentProp = so.FindProperty("m_Descent");
            if (descentProp != null) descentProp.floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(font);
        }

        // Complete crisp 5x7 bitmap font table (ASCII 32..126)
        private static readonly Dictionary<char, string[]> Glyph5x7 = new Dictionary<char, string[]>
        {
            [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." },
            ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
            ['"'] = new[] { ".#.#.", ".#.#.", ".....", ".....", ".....", ".....", "....." },
            ['#'] = new[] { ".#.#.", ".#.#.", "#####", ".#.#.", "#####", ".#.#.", ".#.#." },
            ['$'] = new[] { "..#..", ".####", "#.#..", ".###.", "..#.#", "####.", "..#.." },
            ['%'] = new[] { "##..#", "##.#.", "...#.", "..#..", ".#...", ".#.##", "#..##" },
            ['&'] = new[] { ".##..", "#..#.", ".##..", "###.#", "#..#.", "#..#.", ".##.#" },
            ['\''] = new[] { "..#..", "..#..", ".#...", ".....", ".....", ".....", "....." },
            ['('] = new[] { "...#.", "..#..", ".#...", ".#...", ".#...", "..#..", "...#." },
            [')'] = new[] { ".#...", "..#..", "...#.", "...#.", "...#.", "..#..", ".#..." },
            ['*'] = new[] { ".....", "#.#.#", ".###.", "#####", ".###.", "#.#.#", "....." },
            ['+'] = new[] { ".....", "..#..", "..#..", "#####", "..#..", "..#..", "....." },
            [','] = new[] { ".....", ".....", ".....", ".....", "..#..", "..#..", ".#..." },
            ['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." },
            ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", ".##..", ".##.." },
            ['/'] = new[] { "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#...." },
            ['0'] = new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." },
            ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['2'] = new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" },
            ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
            ['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." },
            ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
            ['6'] = new[] { ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###." },
            ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
            ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
            ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." },
            [':'] = new[] { ".....", ".##..", ".##..", ".....", ".##..", ".##..", "....." },
            [';'] = new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", ".#..." },
            ['<'] = new[] { "...#.", "..#..", ".#...", "#....", ".#...", "..#..", "...#." },
            ['='] = new[] { ".....", ".....", "#####", ".....", "#####", ".....", "....." },
            ['>'] = new[] { ".#...", "..#..", "...#.", "....#", "...#.", "..#..", ".#..." },
            ['?'] = new[] { ".###.", "#...#", "....#", "..##.", "..#..", ".....", "..#.." },
            ['@'] = new[] { ".###.", "#...#", "#.###", "#.#.#", "#.###", "#....", ".###." },
            ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
            ['C'] = new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." },
            ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
            ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
            ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
            ['G'] = new[] { ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".###." },
            ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['I'] = new[] { ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.." },
            ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
            ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
            ['M'] = new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" },
            ['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" },
            ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
            ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
            ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
            ['S'] = new[] { ".###.", "#...#", "#....", ".###.", "....#", "#...#", ".###." },
            ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
            ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", ".#.#.", ".#.#.", "..#.." },
            ['W'] = new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" },
            ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
            ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
            ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
            ['['] = new[] { ".###.", ".#...", ".#...", ".#...", ".#...", ".#...", ".###." },
            ['\\'] = new[] { "#....", ".#...", ".#...", "..#..", "...#.", "...#.", "....#" },
            [']'] = new[] { ".###.", "...#.", "...#.", "...#.", "...#.", "...#.", ".###." },
            ['^'] = new[] { "..#..", ".#.#.", "#...#", ".....", ".....", ".....", "....." },
            ['_'] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "#####" },
            ['`'] = new[] { ".#...", "..#..", ".....", ".....", ".....", ".....", "....." },
            ['{'] = new[] { "..##.", ".#...", ".#...", "#....", ".#...", ".#...", "..##." },
            ['|'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
            ['}'] = new[] { ".##..", "...#.", "...#.", "....#", "...#.", "...#.", ".##.." },
            ['~'] = new[] { ".....", ".#...", "#.#.#", "...#.", ".....", ".....", "....." },
        };

        private static string[] GetGlyph5x7(char c)
        {
            if (c >= 'a' && c <= 'z') c = char.ToUpperInvariant(c);
            if (Glyph5x7.TryGetValue(c, out string[] g)) return g;
            return Glyph5x7['?'];
        }

        // ============================================================
        // 2. PLAYER CURSOR ROBOT SPRITES (16x16, 16 PPU, centered pivot)
        // ============================================================
        private static void GeneratePlayerSprites()
        {
            DrawPlayerFrame("Player_Idle0", 0, 0, false, false, false);
            DrawPlayerFrame("Player_Idle1", 0, 1, false, false, false);
            DrawPlayerFrame("Player_Run0", 1, 0, false, false, false);
            DrawPlayerFrame("Player_Run1", 2, 0, false, false, false);
            DrawPlayerFrame("Player_Run2", 3, 0, false, false, false);
            DrawPlayerFrame("Player_Run3", 4, 0, false, false, false);
            DrawPlayerFrame("Player_Jump", 0, -1, true, false, false);
            DrawPlayerFrame("Player_Fall", 0, 1, true, false, false);
            DrawPlayerFrame("Player_Wall", 0, 0, false, true, false);
            DrawPlayerFrame("Player_Dash", 0, 0, false, false, true);
        }

        private static void DrawPlayerFrame(string name, int legPose, int bobY, bool stretch, bool wall, bool dash)
        {
            Texture2D tex = CreateBlank(16, 16, Color.clear);
            Color outline = RetroPalette.ScreenBg;
            Color dark = RetroPalette.PhosphorDark;
            Color main = RetroPalette.PhosphorMain;
            Color bright = RetroPalette.PhosphorBright;
            Color amber = RetroPalette.AmberAccent;

            int y = 2 + bobY;
            if (dash)
            {
                // Sleek forward-leaning terminal streak
                FillRect(tex, 1, 4, 13, 8, outline);
                FillRect(tex, 2, 5, 11, 6, main);
                FillRect(tex, 6, 6, 6, 4, dark);
                SetPx(tex, 9, 7, bright);
                SetPx(tex, 11, 7, bright);
                // Trailing phosphor streaks
                FillRect(tex, 0, 5, 2, 1, bright);
                FillRect(tex, 0, 7, 3, 1, amber);
                FillRect(tex, 0, 9, 2, 1, main);
                // Little feet tucked back
                FillRect(tex, 2, 12, 3, 2, main);
                FillRect(tex, 6, 12, 2, 1, dark);
                ApplyPixelOutline(tex, outline);
                tex.Apply();
                SavePngAndConfigure(tex, $"{SpritesDir}/{name}.png", true, 16f);
                return;
            }

            // Antenna cursor beacon on top
            int antX = wall ? 9 : 8;
            FillRect(tex, antX, Mathf.Max(0, y - 2), 1, 2, main);
            FillRect(tex, antX - 1, Mathf.Max(0, y - 3), 3, 1, bobY == 0 ? bright : amber);

            // Retro CRT robot chassis head/body
            int bx = 3;
            int bw = 10;
            int bh = stretch ? 9 : 8;
            FillRect(tex, bx, y, bw, bh, outline);
            FillRect(tex, bx + 1, y + 1, bw - 2, bh - 2, main);
            // Bright bevel top edge
            FillRect(tex, bx + 1, y + 1, bw - 2, 1, bright);

            // Screen face inset
            FillRect(tex, bx + 2, y + 2, bw - 4, 4, dark);
            // Expressive pixel eyes facing right
            int eyeShift = wall ? 0 : 1;
            SetPx(tex, bx + 3 + eyeShift, y + 3, bright);
            SetPx(tex, bx + 3 + eyeShift, y + 4, bright);
            SetPx(tex, bx + 6 + eyeShift, y + 3, bright);
            SetPx(tex, bx + 6 + eyeShift, y + 4, bright);
            // Tiny amber chest status LED
            SetPx(tex, bx + 2, y + bh - 2, amber);

            // Legs / Arms
            int legY = y + bh;
            if (wall)
            {
                // Hand gripping right wall + tucked feet
                FillRect(tex, bx + bw, y + 3, 2, 2, bright);
                FillRect(tex, bx + 2, legY, 2, 3, main);
                FillRect(tex, bx + 6, legY + 1, 2, 2, main);
            }
            else if (legPose == 1)
            {
                FillRect(tex, bx + 1, legY, 2, 3, main);
                FillRect(tex, bx + 7, legY, 2, 2, main);
            }
            else if (legPose == 2)
            {
                FillRect(tex, bx + 2, legY, 2, 2, main);
                FillRect(tex, bx + 6, legY, 2, 3, main);
            }
            else if (legPose == 3)
            {
                FillRect(tex, bx + 0, legY, 3, 2, main);
                FillRect(tex, bx + 7, legY, 2, 3, main);
            }
            else if (legPose == 4)
            {
                FillRect(tex, bx + 3, legY, 2, 3, main);
                FillRect(tex, bx + 7, legY, 3, 2, main);
            }
            else
            {
                FillRect(tex, bx + 2, legY, 2, 3, main);
                FillRect(tex, bx + 6, legY, 2, 3, main);
            }

            ApplyPixelOutline(tex, outline);
            tex.Apply();
            SavePngAndConfigure(tex, $"{SpritesDir}/{name}.png", true, 16f);
        }

        private static void ApplyPixelOutline(Texture2D tex, Color outlineCol)
        {
            int w = tex.width;
            int h = tex.height;
            Color[] src = tex.GetPixels();
            Color[] dst = (Color[])src.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a > 0.05f) continue;
                    bool neighborOpaque =
                        (x > 0 && src[y * w + (x - 1)].a > 0.05f) ||
                        (x < w - 1 && src[y * w + (x + 1)].a > 0.05f) ||
                        (y > 0 && src[(y - 1) * w + x].a > 0.05f) ||
                        (y < h - 1 && src[(y + 1) * w + x].a > 0.05f);
                    if (neighborOpaque)
                    {
                        dst[y * w + x] = outlineCol;
                    }
                }
            }
            tex.SetPixels(dst);
        }

        // ============================================================
        // 3. TILES & INTERACTIVE OBJECTS (16 PPU)
        // ============================================================
        private static void GenerateTileAndPropSprites()
        {
            Color bg = new Color(0.055f, 0.180f, 0.055f, 1f); // #0E2E0E
            Color bgDeep = new Color(0.032f, 0.110f, 0.032f, 1f);
            Color edgeDark = RetroPalette.PhosphorDark;
            Color main = RetroPalette.PhosphorMain;
            Color bright = RetroPalette.PhosphorBright;
            Color amber = RetroPalette.AmberAccent;
            Color amberBright = RetroPalette.AmberBright;
            Color red = RetroPalette.CrimsonHazard;
            Color redDark = RetroPalette.CrimsonDark;

            // Tile_SolidTop
            {
                Texture2D t = CreateBlank(16, 16, bg);
                DrawRectOutline(t, 0, 0, 16, 16, edgeDark);
                // Glowing 2px circuit top edge
                FillRect(t, 0, 0, 16, 2, main);
                SetPx(t, 2, 0, bright); SetPx(t, 3, 0, bright);
                SetPx(t, 8, 0, bright); SetPx(t, 12, 0, bright);
                SetPx(t, 13, 0, bright);
                // Subtle etched traces
                FillRect(t, 2, 4, 4, 1, bgDeep);
                FillRect(t, 9, 6, 5, 1, bgDeep);
                FillRect(t, 4, 10, 6, 1, bgDeep);
                SetPx(t, 7, 10, edgeDark);
                SetPx(t, 12, 12, edgeDark);
                SetPx(t, 2, 13, edgeDark);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Tile_SolidTop.png", true, 16f);
            }

            // Tile_SolidBody
            {
                Texture2D t = CreateBlank(16, 16, bg);
                DrawRectOutline(t, 0, 0, 16, 16, edgeDark);
                FillRect(t, 2, 3, 5, 1, bgDeep);
                FillRect(t, 9, 7, 4, 1, bgDeep);
                FillRect(t, 3, 11, 8, 1, bgDeep);
                SetPx(t, 13, 3, edgeDark);
                SetPx(t, 2, 8, edgeDark);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Tile_SolidBody.png", true, 16f);
            }

            // Tile_CodeBlockA ('01')
            {
                Texture2D t = CreateBlank(16, 16, bg);
                DrawRectOutline(t, 0, 0, 16, 16, edgeDark);
                // Tiny '0'
                DrawRectOutline(t, 3, 5, 4, 6, bgDeep);
                // Tiny '1'
                FillRect(t, 10, 5, 1, 6, bgDeep);
                SetPx(t, 9, 6, bgDeep);
                FillRect(t, 9, 10, 3, 1, bgDeep);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Tile_CodeBlockA.png", true, 16f);
            }

            // Tile_CodeBlockB ('[]')
            {
                Texture2D t = CreateBlank(16, 16, bg);
                DrawRectOutline(t, 0, 0, 16, 16, edgeDark);
                // '['
                FillRect(t, 3, 4, 1, 8, bgDeep);
                FillRect(t, 3, 4, 3, 1, bgDeep);
                FillRect(t, 3, 11, 3, 1, bgDeep);
                // ']'
                FillRect(t, 12, 4, 1, 8, bgDeep);
                FillRect(t, 10, 4, 3, 1, bgDeep);
                FillRect(t, 10, 11, 3, 1, bgDeep);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Tile_CodeBlockB.png", true, 16f);
            }

            // Tile_Crumble & Tile_CrumbleWarn
            for (int w = 0; w < 2; w++)
            {
                bool warn = (w == 1);
                Texture2D t = CreateBlank(16, 16, warn ? new Color(0.24f, 0.09f, 0.03f, 1f) : bgDeep);
                Color border = warn ? red : amber;
                Color slash = warn ? amberBright : amber;
                // Dashed outline
                for (int i = 0; i < 16; i++)
                {
                    if ((i / 2) % 2 == 0)
                    {
                        SetPx(t, i, 0, border);
                        SetPx(t, i, 15, border);
                        SetPx(t, 0, i, border);
                        SetPx(t, 15, i, border);
                    }
                }
                // Fault slashes ///
                for (int k = 0; k < 3; k++)
                {
                    int sx = 3 + k * 4;
                    for (int dy = 0; dy < 8; dy++)
                    {
                        SetPx(t, sx + (dy / 2), 11 - dy, slash);
                    }
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{(warn ? "Tile_CrumbleWarn" : "Tile_Crumble")}.png", true, 16f);
            }

            // Tile_BouncePad & Pressed
            for (int p = 0; p < 2; p++)
            {
                bool pressed = (p == 1);
                Texture2D t = CreateBlank(16, 16, Color.clear);
                int topY = pressed ? 10 : 6;
                // Solid base terminal
                FillRect(t, 1, 13, 14, 3, edgeDark);
                FillRect(t, 2, 13, 12, 1, main);
                // Spring coil struts
                FillRect(t, 3, topY + 2, 2, 13 - (topY + 2), amber);
                FillRect(t, 11, topY + 2, 2, 13 - (topY + 2), amber);
                // Top amber plate
                FillRect(t, 1, topY, 14, 3, amber);
                FillRect(t, 2, topY, 12, 1, amberBright);
                // Double upward chevrons ^^
                if (!pressed)
                {
                    SetPx(t, 5, 3, amberBright); SetPx(t, 4, 4, amber); SetPx(t, 6, 4, amber);
                    SetPx(t, 10, 3, amberBright); SetPx(t, 9, 4, amber); SetPx(t, 11, 4, amber);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{(pressed ? "Tile_BouncePadPressed" : "Tile_BouncePad")}.png", true, 16f);
            }

            // Sprite_DashNode ([+])
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // Amber diamond ring
                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        int d = Mathf.Abs(x - 7) + Mathf.Abs(y - 7);
                        if (d == 6) SetPx(t, x, y, amber);
                        else if (d == 5) SetPx(t, x, y, amberBright);
                        else if (d < 5) SetPx(t, x, y, new Color(0.18f, 0.12f, 0.02f, 0.85f));
                    }
                }
                // Crisp '+' center
                FillRect(t, 7, 5, 1, 5, amberBright);
                FillRect(t, 5, 7, 5, 1, amberBright);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_DashNode.png", true, 16f);
            }

            // Sprite_SpikeUp (dual jagged crimson error teeth)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // Base bar
                FillRect(t, 0, 13, 16, 3, redDark);
                FillRect(t, 0, 12, 16, 1, red);
                // Left tooth
                for (int row = 0; row < 10; row++)
                {
                    int w = Mathf.Max(1, (row * 7) / 10);
                    int x0 = 4 - w / 2;
                    FillRect(t, x0, 3 + row, w, 1, red);
                    if (row < 3) SetPx(t, 4, 3 + row, amberBright);
                }
                // Right tooth
                for (int row = 0; row < 10; row++)
                {
                    int w = Mathf.Max(1, (row * 7) / 10);
                    int x0 = 12 - w / 2;
                    FillRect(t, x0, 3 + row, w, 1, red);
                    if (row < 3) SetPx(t, 12, 3 + row, amberBright);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_SpikeUp.png", true, 16f);
            }

            // Sprite_CheckpointOff & On (16x24 terminal stand)
            for (int on = 0; on < 2; on++)
            {
                bool active = (on == 1);
                Texture2D t = CreateBlank(16, 24, Color.clear);
                // Stand base
                FillRect(t, 3, 21, 10, 3, edgeDark);
                FillRect(t, 4, 21, 8, 1, active ? main : RetroPalette.BgCodeMid);
                // Pole
                FillRect(t, 7, 6, 2, 15, edgeDark);
                FillRect(t, 7, 6, 1, 15, active ? main : RetroPalette.BgCodeMid);
                // Flag / terminal head
                FillRect(t, 4, 2, 8, 6, active ? main : RetroPalette.BgCodeMid);
                FillRect(t, 5, 3, 6, 4, RetroPalette.ScreenBg);
                FillRect(t, 6, 4, 4, 2, active ? amberBright : edgeDark);
                if (active)
                {
                    // Flag pennant extending right
                    FillRect(t, 12, 3, 4, 3, amber);
                    SetPx(t, 14, 4, amberBright);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{(active ? "Sprite_CheckpointOn" : "Sprite_CheckpointOff")}.png", true, 16f);
            }

            // Sprite_ExitGate (24x32 double-line code terminal portal)
            {
                Texture2D t = CreateBlank(24, 32, Color.clear);
                // Outer glowing frame
                DrawRectOutline(t, 1, 2, 22, 30, main);
                DrawRectOutline(t, 2, 3, 20, 28, bright);
                // Inner dark portal with green scan column lines
                FillRect(t, 4, 5, 16, 25, RetroPalette.ScreenBg);
                for (int y = 6; y < 29; y += 2)
                {
                    FillRect(t, 5, y, 14, 1, bg);
                }
                // Vertical data stream highlights
                FillRect(t, 7, 7, 1, 20, edgeDark);
                FillRect(t, 11, 6, 2, 22, main);
                FillRect(t, 16, 9, 1, 17, edgeDark);
                // Header beacon bar [RET 0]
                FillRect(t, 3, 0, 18, 4, main);
                FillRect(t, 5, 1, 14, 2, bright);
                SetPx(t, 7, 1, amberBright);
                SetPx(t, 11, 1, RetroPalette.ScreenBg);
                SetPx(t, 16, 1, amberBright);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_ExitGate.png", true, 16f);
            }

            // Sprite_Turret & Sprite_TurretWarn (16x16, authored facing RIGHT)
            for (int w = 0; w < 2; w++)
            {
                bool warn = (w == 1);
                Texture2D t = CreateBlank(16, 16, Color.clear);
                Color body = warn ? edgeDark : bg;
                Color trim = warn ? red : main;
                Color core = warn ? amberBright : amber;

                // Heavy square chassis
                FillRect(t, 1, 2, 10, 12, edgeDark);
                FillRect(t, 2, 3, 8, 10, body);
                DrawRectOutline(t, 1, 2, 10, 12, trim);
                // Crimson hazard band
                FillRect(t, 2, 4, 2, 8, redDark);
                FillRect(t, 3, 4, 1, 8, warn ? amberBright : red);
                // Barrel pointing right
                FillRect(t, 10, 5, 5, 6, edgeDark);
                FillRect(t, 10, 6, 5, 4, body);
                FillRect(t, 14, 5, 2, 6, trim);
                // Muzzle energy core
                FillRect(t, 11, 7, 4, 2, core);
                if (warn)
                {
                    FillRect(t, 14, 6, 2, 4, amberBright);
                }
                // Status lamp on chassis center
                FillRect(t, 6, 6, 3, 4, RetroPalette.ScreenBg);
                FillRect(t, 7, 7, 1, 2, warn ? red : amber);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{(warn ? "Sprite_TurretWarn" : "Sprite_Turret")}.png", true, 16f);
            }

            // Sprite_Projectile (16x16 glowing diamond energy bolt, AmberBright core + CrimsonHazard ring)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        int d = Mathf.Abs(x - 7) + Mathf.Abs(y - 7);
                        if (d == 5 || d == 4) SetPx(t, x, y, red);
                        else if (d == 3) SetPx(t, x, y, amber);
                        else if (d <= 2) SetPx(t, x, y, amberBright);
                    }
                }
                // Subtle directional chevron highlight
                SetPx(t, 12, 7, amberBright);
                SetPx(t, 13, 7, amber);
                SetPx(t, 3, 7, red);
                SetPx(t, 2, 7, redDark);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_Projectile.png", true, 16f);
            }

            // Sprite_LightningEmitter (16x16 industrial Tesla cap facing UP)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // Base block
                FillRect(t, 1, 10, 14, 6, edgeDark);
                FillRect(t, 2, 11, 12, 4, bg);
                FillRect(t, 2, 10, 12, 1, main);
                // Amber warning strip
                FillRect(t, 3, 12, 10, 2, amber);
                FillRect(t, 5, 12, 2, 2, RetroPalette.ScreenBg);
                FillRect(t, 9, 12, 2, 2, RetroPalette.ScreenBg);
                // Electrode tower
                FillRect(t, 5, 5, 6, 5, edgeDark);
                FillRect(t, 6, 5, 4, 5, main);
                // Crimson tip prong
                FillRect(t, 6, 2, 4, 3, red);
                FillRect(t, 7, 1, 2, 2, amberBright);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_LightningEmitter.png", true, 16f);
            }

            // Sprite_LightningBeam0 & Sprite_LightningBeam1 (16x16 vertical jagged arc, NO cyan!)
            for (int f = 0; f < 2; f++)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                int[] xOff = f == 0
                    ? new[] { 7, 8, 9, 8, 6, 5, 6, 8, 10, 9, 7, 5, 6, 8, 9, 7 }
                    : new[] { 8, 7, 5, 6, 8, 10, 9, 7, 5, 6, 8, 10, 9, 7, 6, 8 };

                for (int y = 0; y < 16; y++)
                {
                    int cx = xOff[y];
                    SetPx(t, cx - 2, y, red);
                    SetPx(t, cx + 2, y, red);
                    SetPx(t, cx - 1, y, amber);
                    SetPx(t, cx + 1, y, amber);
                    SetPx(t, cx, y, amberBright);
                }
                // Secondary thin crackle branch
                for (int y = 2; y < 14; y += 3)
                {
                    int bx = f == 0 ? 11 - (y % 4) : 4 + (y % 4);
                    SetPx(t, bx, y, red);
                    SetPx(t, bx, y + 1, amber);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_LightningBeam{f}.png", true, 16f);
            }

            // Sprite_LightningWarn (16x16 vertical amber dashed telegraph line)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                for (int y = 0; y < 16; y++)
                {
                    if ((y % 4) < 2)
                    {
                        SetPx(t, 7, y, amber);
                        SetPx(t, 8, y, amberBright);
                    }
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_LightningWarn.png", true, 16f);
            }

            // Sprite_PatrolSaw (16x16 8-tooth spinning crimson sawblade)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // Center disc
                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        float dx = x - 7.5f;
                        float dy = y - 7.5f;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (dist <= 1.8f) SetPx(t, x, y, RetroPalette.ScreenBg);
                        else if (dist <= 3.1f) SetPx(t, x, y, amberBright);
                        else if (dist <= 4.3f) SetPx(t, x, y, amber);
                        else if (dist <= 5.6f) SetPx(t, x, y, red);
                    }
                }
                // 4 cardinal sharp teeth
                FillRect(t, 7, 0, 2, 3, red); SetPx(t, 7, 0, amberBright);
                FillRect(t, 7, 13, 2, 3, red); SetPx(t, 8, 15, amberBright);
                FillRect(t, 0, 7, 3, 2, red); SetPx(t, 0, 8, amberBright);
                FillRect(t, 13, 7, 3, 2, red); SetPx(t, 15, 7, amberBright);
                // 4 diagonal sharp teeth
                FillRect(t, 2, 2, 2, 2, red); SetPx(t, 2, 2, amberBright);
                FillRect(t, 12, 2, 2, 2, red); SetPx(t, 13, 2, amberBright);
                FillRect(t, 2, 12, 2, 2, red); SetPx(t, 2, 13, amberBright);
                FillRect(t, 12, 12, 2, 2, red); SetPx(t, 13, 13, amberBright);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_PatrolSaw.png", true, 16f);
            }

            // Sprite_DoorSwitchOff & On (16x16 keycard/lock terminal)
            for (int on = 0; on < 2; on++)
            {
                bool active = (on == 1);
                Texture2D t = CreateBlank(16, 16, Color.clear);
                Color frame = active ? main : amber;
                Color accent = active ? bright : amberBright;

                // Terminal housing
                DrawRectOutline(t, 2, 2, 12, 12, frame);
                FillRect(t, 3, 3, 10, 10, RetroPalette.ScreenBg);
                if (!active)
                {
                    // Closed padlock / key symbol in amber
                    FillRect(t, 6, 4, 4, 2, accent);
                    SetPx(t, 5, 5, frame); SetPx(t, 10, 5, frame);
                    SetPx(t, 5, 6, frame); SetPx(t, 10, 6, frame);
                    FillRect(t, 4, 7, 8, 5, frame);
                    FillRect(t, 7, 8, 2, 3, RetroPalette.ScreenBg);
                }
                else
                {
                    // Bright checkmark / unlocked terminal
                    FillRect(t, 4, 8, 2, 2, accent);
                    FillRect(t, 5, 9, 2, 2, accent);
                    FillRect(t, 6, 10, 2, 2, accent);
                    FillRect(t, 7, 9, 2, 2, accent);
                    FillRect(t, 8, 8, 2, 2, accent);
                    FillRect(t, 9, 7, 2, 2, accent);
                    FillRect(t, 10, 6, 2, 2, accent);
                    FillRect(t, 11, 5, 1, 2, accent);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{(active ? "Sprite_DoorSwitchOn" : "Sprite_DoorSwitchOff")}.png", true, 16f);
            }

            // Sprite_SecurityDoor (16x16 hazard-striped energy gate tile)
            {
                Texture2D t = CreateBlank(16, 16, RetroPalette.ScreenBg);
                DrawRectOutline(t, 0, 0, 16, 16, amber);
                DrawRectOutline(t, 1, 1, 14, 14, redDark);
                // Diagonal caution bars
                for (int y = 2; y < 14; y++)
                {
                    for (int x = 2; x < 14; x++)
                    {
                        int stripe = ((x + y) / 3) % 2;
                        if (stripe == 0)
                            SetPx(t, x, y, amberBright);
                        else
                            SetPx(t, x, y, redDark);
                    }
                }
                // Horizontal laser lock bars
                FillRect(t, 0, 4, 16, 1, amberBright);
                FillRect(t, 0, 11, 16, 1, amberBright);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_SecurityDoor.png", true, 16f);
            }

            // Sprite_Star (16x16 juicy 5-point pixel star with dark outline)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // Crisp hand-crafted 5-point star silhouette
                string[] shape =
                {
                    "................",
                    ".......##.......",
                    "......####......",
                    "......####......",
                    "..############..",
                    "...##########...",
                    "....########....",
                    "....########....",
                    "...##########...",
                    "...####..####...",
                    "..####....####..",
                    "..###......###..",
                    "..##........##..",
                    "................",
                    "................",
                    "................"
                };
                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        if (shape[y][x] == '#')
                        {
                            bool topLeftLit = (y < 7) || (x < 7 && y < 10);
                            SetPx(t, x, y, topLeftLit ? amberBright : amber);
                        }
                    }
                }
                // Bright center sparkle
                SetPx(t, 7, 5, Color.white);
                SetPx(t, 8, 5, amberBright);
                SetPx(t, 7, 6, amberBright);
                ApplyPixelOutline(t, RetroPalette.ScreenBg);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_Star.png", true, 16f);
            }

            // Tile_OneWayPlatform (16x16: crisp flat phosphor dual-rail light bridge, yTop 0..3 only, yTop 4..15 fully transparent)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // yTop=0: bright top surface with subtle main dashes every 4px
                FillRect(t, 0, 0, 16, 1, bright);
                for (int x = 3; x < 16; x += 4)
                    SetPx(t, x, 0, main);
                // yTop=1: solid phosphor main girder
                FillRect(t, 0, 1, 16, 1, main);
                // yTop=2: inner recessed slot with horizontal pulse dashes
                FillRect(t, 0, 2, 16, 1, bgDeep);
                for (int x = 1; x < 16; x += 4)
                {
                    FillRect(t, x, 2, 2, 1, main);
                }
                // yTop=3: flat dark phosphor bottom trim (zero protrusions below)
                FillRect(t, 0, 3, 16, 1, edgeDark);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Tile_OneWayPlatform.png", true, 16f);
            }

            // Tile_MovingPlatform (16x16: top 10px industrial amber caution rim + phosphor core stripe + bottom slide rail)
            {
                Texture2D t = CreateBlank(16, 16, Color.clear);
                // Top 10px shuttle chassis (yTop: 0..9)
                FillRect(t, 0, 0, 16, 10, bgDeep);
                DrawRectOutline(t, 0, 0, 16, 10, amber);
                // Top caution rim with bright highlights
                FillRect(t, 0, 0, 16, 1, amberBright);
                FillRect(t, 0, 1, 16, 2, amber);
                for (int x = 1; x < 15; x += 4)
                {
                    FillRect(t, x, 1, 2, 2, RetroPalette.ScreenBg);
                }
                // Phosphor green core energy stripe across middle
                FillRect(t, 1, 4, 14, 3, edgeDark);
                FillRect(t, 2, 5, 12, 1, main);
                SetPx(t, 4, 5, bright);
                SetPx(t, 7, 5, bright);
                SetPx(t, 8, 5, bright);
                SetPx(t, 11, 5, bright);
                // Bottom mechanical rail / slide teeth details
                FillRect(t, 0, 8, 16, 2, edgeDark);
                FillRect(t, 1, 8, 14, 1, amber);
                for (int x = 2; x < 15; x += 4)
                {
                    FillRect(t, x, 9, 2, 1, amberBright);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Tile_MovingPlatform.png", true, 16f);
            }
        }

        // ============================================================
        // 3B. UI PIXEL ICONS (16x16 pure white, tinted by Image.color)
        // ============================================================
        private static void GenerateUiIconSprites()
        {
            Color w = Color.white;
            Color clear = Color.clear;

            // Sprite_LockIcon (padlock with arched shackle & keyhole cutout)
            {
                Texture2D t = CreateBlank(16, 16, clear);
                // Top shackle arch
                FillRect(t, 5, 1, 6, 2, w);
                FillRect(t, 4, 2, 2, 5, w);
                FillRect(t, 10, 2, 2, 5, w);
                // Lock body
                FillRect(t, 2, 7, 12, 8, w);
                // Soften corners slightly
                SetPx(t, 2, 7, clear); SetPx(t, 13, 7, clear);
                SetPx(t, 2, 14, clear); SetPx(t, 13, 14, clear);
                // Keyhole cutout
                FillRect(t, 7, 9, 2, 2, clear);
                FillRect(t, 7, 11, 2, 2, clear);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_LockIcon.png", true, 16f);
            }

            // Sprite_GearIcon (8-tooth retro settings cog with center hole)
            {
                Texture2D t = CreateBlank(16, 16, clear);
                // Outer ring body
                FillRect(t, 4, 4, 8, 8, w);
                FillRect(t, 3, 5, 10, 6, w);
                FillRect(t, 5, 3, 6, 10, w);
                // Cardinal teeth
                FillRect(t, 7, 1, 2, 2, w);  // N
                FillRect(t, 7, 13, 2, 2, w); // S
                FillRect(t, 1, 7, 2, 2, w);  // W
                FillRect(t, 13, 7, 2, 2, w); // E
                // Diagonal teeth
                FillRect(t, 2, 2, 2, 2, w);   // NW
                FillRect(t, 12, 2, 2, 2, w);  // NE
                FillRect(t, 2, 12, 2, 2, w);  // SW
                FillRect(t, 12, 12, 2, 2, w); // SE
                // Center axle hole
                FillRect(t, 6, 6, 4, 4, clear);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_GearIcon.png", true, 16f);
            }

            // Sprite_CheckIcon (bold crisp checkmark)
            {
                Texture2D t = CreateBlank(16, 16, clear);
                FillRect(t, 2, 8, 2, 2, w);
                FillRect(t, 3, 9, 2, 2, w);
                FillRect(t, 4, 10, 2, 2, w);
                FillRect(t, 5, 11, 2, 2, w);
                FillRect(t, 6, 10, 2, 2, w);
                FillRect(t, 7, 9, 2, 2, w);
                FillRect(t, 8, 8, 2, 2, w);
                FillRect(t, 9, 7, 2, 2, w);
                FillRect(t, 10, 6, 2, 2, w);
                FillRect(t, 11, 5, 2, 2, w);
                FillRect(t, 12, 4, 2, 2, w);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_CheckIcon.png", true, 16f);
            }

            // Sprite_PlayIcon (crisp right-pointing play triangle)
            {
                Texture2D t = CreateBlank(16, 16, clear);
                for (int i = 0; i < 6; i++)
                {
                    int x = 3 + i * 2;
                    int yTop = 2 + i;
                    int h = 12 - i * 2;
                    if (h > 0)
                        FillRect(t, x, yTop, 2, h, w);
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_PlayIcon.png", true, 16f);
            }

            // Sprite_StarIcon (16x16 pure white filled 5-point star)
            {
                Texture2D t = CreateBlank(16, 16, clear);
                string[] shape =
                {
                    "................",
                    ".......##.......",
                    "......####......",
                    "......####......",
                    ".##############.",
                    "..############..",
                    "...##########...",
                    "...##########...",
                    "..############..",
                    "..####....####..",
                    ".####......####.",
                    ".###........###.",
                    ".##..........##.",
                    "................",
                    "................",
                    "................"
                };
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        if (shape[y][x] == '#')
                            SetPx(t, x, y, w);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_StarIcon.png", true, 16f);
            }

            // Sprite_StarEmptyIcon (16x16 pure white hollow 5-point star outline)
            {
                Texture2D t = CreateBlank(16, 16, clear);
                string[] shape =
                {
                    "................",
                    ".......##.......",
                    "......#..#......",
                    "......#..#......",
                    ".#####....#####.",
                    "..#..........#..",
                    "...#........#...",
                    "...#........#...",
                    "..#..........#..",
                    "..#...####...#..",
                    ".#..##....##..#.",
                    ".###........###.",
                    ".##..........##.",
                    "................",
                    "................",
                    "................"
                };
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        if (shape[y][x] == '#')
                            SetPx(t, x, y, w);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Sprite_StarEmptyIcon.png", true, 16f);
            }
        }

        // ============================================================
        // 4. ASCII PIXEL PARTICLE SPRITES (8x8 pure white glyphs)
        // ============================================================
        private static void GenerateParticleSprites()
        {
            // Pixel square
            {
                Texture2D t = CreateBlank(8, 8, Color.clear);
                FillRect(t, 1, 1, 6, 6, Color.white);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Particle_Pixel.png", true, 16f);
            }
            // '0'
            DrawGlyphParticle("Particle_Zero", GetGlyph5x7('0'));
            // '1'
            DrawGlyphParticle("Particle_One", GetGlyph5x7('1'));
            // ';'
            DrawGlyphParticle("Particle_Semi", GetGlyph5x7(';'));
            // Spark diamond
            {
                Texture2D t = CreateBlank(8, 8, Color.clear);
                FillRect(t, 3, 1, 2, 6, Color.white);
                FillRect(t, 1, 3, 6, 2, Color.white);
                SetPx(t, 2, 2, Color.white); SetPx(t, 5, 2, Color.white);
                SetPx(t, 2, 5, Color.white); SetPx(t, 5, 5, Color.white);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Particle_Spark.png", true, 16f);
            }
        }

        private static void DrawGlyphParticle(string name, string[] glyph)
        {
            Texture2D t = CreateBlank(8, 8, Color.clear);
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 5; x++)
                    if (glyph[y][x] == '#') SetPx(t, x + 1, y, Color.white);
            t.Apply();
            SavePngAndConfigure(t, $"{SpritesDir}/{name}.png", true, 16f);
        }

        // ============================================================
        // 5. PARALLAX BACKGROUND TEXTURES (low contrast dark green)
        // ============================================================
        private static void GenerateParallaxTextures()
        {
            // Bg_GridTile 64x64
            {
                Texture2D t = CreateBlank(64, 64, Color.clear);
                Color gridLine = new Color(0.18f, 0.56f, 0.18f, 0.55f);
                Color subDot = new Color(0.12f, 0.36f, 0.12f, 0.35f);
                for (int i = 0; i < 64; i++)
                {
                    SetPx(t, i, 0, gridLine);
                    SetPx(t, 0, i, gridLine);
                    if (i % 8 == 0)
                    {
                        SetPx(t, i, 32, subDot);
                        SetPx(t, 32, i, subDot);
                    }
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Bg_GridTile.png", false, 16f, null, TextureWrapMode.Repeat);
            }

            // Bg_CodeColumn 128x128 (subtle hex/asm lines)
            {
                Texture2D t = CreateBlank(128, 128, Color.clear);
                string[] lines =
                {
                    "0x0040 MOV AX",
                    "JMP 0x1F",
                    "INT 21H",
                    "RET 0;",
                    "PUSH BX",
                    "XOR CX,CX",
                    "NOP ;94",
                    "CALL BOOT"
                };
                Color ink = new Color(0.32f, 0.90f, 0.32f, 0.48f);
                for (int row = 0; row < lines.Length; row++)
                {
                    string line = lines[row];
                    int baseY = row * 16 + 4;
                    int baseX = (row % 2 == 0) ? 4 : 38;
                    for (int ci = 0; ci < line.Length; ci++)
                    {
                        int x = baseX + ci * 6;
                        if (x + 5 >= 128) break;
                        string[] g = GetGlyph5x7(line[ci]);
                        for (int gy = 0; gy < 7; gy++)
                            for (int gx = 0; gx < 5; gx++)
                                if (g[gy][gx] == '#')
                                    SetPx(t, x + gx, baseY + gy, ink);
                    }
                }
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/Bg_CodeColumn.png", false, 16f, null, TextureWrapMode.Repeat);
            }
        }

        private static void GenerateWhiteSquare()
        {
            Texture2D t = CreateBlank(8, 8, Color.white);
            t.Apply();
            SavePngAndConfigure(t, $"{SpritesDir}/Sprite_WhiteSquare.png", true, 16f);
        }

        private static void GenerateGlowCircle()
        {
            const int sz = 32;
            Texture2D t = CreateBlank(sz, sz, Color.clear);
            float center = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / (sz * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    a = Mathf.Pow(a, 1.8f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            SavePngAndConfigure(t, $"{SpritesDir}/Sprite_GlowCircle.png", true, 32f);
            TextureImporter ti = AssetImporter.GetAtPath($"{SpritesDir}/Sprite_GlowCircle.png") as TextureImporter;
            if (ti != null)
            {
                ti.filterMode = FilterMode.Bilinear;
                ti.SaveAndReimport();
            }
        }

        // ============================================================
        // 6. FULL-SCREEN SCULPTED 3D 1920x1080 90s CRT BEZEL PNG
        // ============================================================
        private static void GenerateCrtBezel()
        {
            int W = BezelWidth;
            int H = BezelHeight;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[W * H];

            // Cutout rect in bottom-up coordinates: x=192..1728 (1536w), y=132..996 (864h)
            int cutHalfW = CutoutWidth / 2;   // 768
            int cutHalfH = CutoutHeight / 2;  // 432
            int cutCx = W / 2;                // 960
            int cutCy = H / 2 + CutoutCenterOffsetY; // 564

            int cutX0 = cutCx - cutHalfW; // 192
            int cutX1 = cutCx + cutHalfW; // 1728
            int cutY0 = cutCy - cutHalfH; // 132
            int cutY1 = cutCy + cutHalfH; // 996
            float innerRadius = 26f;

            // Two-tier sculpted bevel bounds
            int t1X0 = 144, t1X1 = 1776, t1Y0 = 88, t1Y1 = 1044;
            int t2X0 = 168, t2X1 = 1752, t2Y0 = 112, t2Y1 = 1016;

            // Strict warm beige ABS plastic & P1 phosphor bounce palette (zero cyan)
            Color outerHi = HexCol("#EBE5D5");
            Color outerMid = HexCol("#CFC7B2");
            Color outerLo = HexCol("#988F7A");
            Color grooveDark = HexCol("#7D7462");
            Color grooveLight = HexCol("#E8E2D0");

            // Tier 1 45-degree mitered slope colors (strong top-left directional light!)
            Color slopeTopOuter = HexCol("#857C68");
            Color slopeTopInner = HexCol("#635B4B");
            Color slopeBotOuter = HexCol("#EFE9DA");
            Color slopeBotInner = HexCol("#DCD4C0");
            Color slopeLeftOuter = HexCol("#A79E89");
            Color slopeLeftInner = HexCol("#877E6A");
            Color slopeRightOuter = HexCol("#DDD6C4");
            Color slopeRightInner = HexCol("#C2B9A4");

            // Tier 2 deep recessed cavity
            Color recessOuter = HexCol("#474136");
            Color recessMid = HexCol("#26231C");
            Color recessDeep = HexCol("#12100C");
            Color phosphorBounce = HexCol("#286E28");

            // Vent & control colors
            Color ventDark = HexCol("#4B4539");
            Color ventMid = HexCol("#736B59");
            Color ventLip = HexCol("#E8E2D2");
            Color badgeBg = HexCol("#1B1916");
            Color notePaper = RetroPalette.NotePaper;

            Vector2[] screws =
            {
                new Vector2(36f, 36f),
                new Vector2(W - 36f, 36f),
                new Vector2(36f, H - 36f),
                new Vector2(W - 36f, H - 36f)
            };

            for (int y = 0; y < H; y++)
            {
                float ny = y / (float)(H - 1);
                for (int x = 0; x < W; x++)
                {
                    float nx = x / (float)(W - 1);

                    // Transparent 16:9 glass opening with rounded tube corners
                    float holeSdf = RoundedBoxSDF(x - cutCx, y - cutCy, cutHalfW, cutHalfH, innerRadius);
                    if (holeSdf <= -1.2f)
                    {
                        pixels[y * W + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Tactile matte ABS plastic micro-grain
                    float grain = (Hash21(x, y) - 0.5f) * 0.024f;

                    // 1) Base full-screen sculpted plastic shell gradient (top-left warm light)
                    float lightGrad = ny * 0.62f + (1f - nx) * 0.38f;
                    Color col = Color.Lerp(outerLo, outerHi, Mathf.Lerp(0.28f, 0.88f, lightGrad));
                    col = Color.Lerp(col, outerMid, 0.30f);

                    // Outer screen-edge curved plastic lip (16px wrap-around bevel on all 4 screen borders)
                    int edgeDist = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y));
                    if (edgeDist < 16)
                    {
                        float tEdge = edgeDist / 16f;
                        bool litEdge = (y >= H - 16) || (x < 16 && y > x);
                        if (x >= W - 16 || y < 16) litEdge = false;
                        Color rimCol = litEdge ? outerHi : HexCol("#7A7260");
                        col = Color.Lerp(rimCol, col, Mathf.Pow(tEdge, 0.68f));
                    }

                    // Two subtle injection-mold parting grooves framing the chassis
                    if ((y == 82 || y == 1062) && x >= 18 && x <= W - 18)
                        col = grooveDark;
                    else if ((y == 81 || y == 1061) && x >= 18 && x <= W - 18)
                        col = grooveLight;

                    bool onSideGrooveX = (x == 132 || x == W - 133);
                    if (onSideGrooveX && y >= 82 && y <= 1062)
                        col = grooveDark;
                    else if ((x == 133 || x == W - 132) && y >= 82 && y <= 1062)
                        col = grooveLight;

                    // 4 subtle recessed corner cross-head screws / structural rivets
                    for (int si = 0; si < screws.Length; si++)
                    {
                        Vector2 sp = screws[si];
                        float sd = Vector2.Distance(new Vector2(x, y), sp);
                        if (sd < 12f)
                        {
                            float dx = x - sp.x;
                            float dy = y - sp.y;
                            if (sd >= 9.5f)
                            {
                                col = (dy > dx) ? grooveDark : grooveLight;
                            }
                            else
                            {
                                col = Color.Lerp(HexCol("#6A6252"), HexCol("#9B927D"), Mathf.Clamp01(0.5f + (dx - dy) * 0.04f));
                                if (Mathf.Abs(dx) < 1.3f && Mathf.Abs(dy) < 5.5f) col = HexCol("#3C372D");
                                if (Mathf.Abs(dy) < 1.3f && Mathf.Abs(dx) < 5.5f) col = HexCol("#3C372D");
                            }
                        }
                    }

                    // 2) Tier 1 wide 45-degree mitered slope (144..1776 x 88..1044)
                    bool inTier1 = (x >= t1X0 && x <= t1X1 && y >= t1Y0 && y <= t1Y1);
                    bool inTier2 = (x >= t2X0 && x <= t2X1 && y >= t2Y0 && y <= t2Y1);

                    if (inTier1 && !inTier2)
                    {
                        float dL = t2X0 - x;
                        float dR = x - t2X1;
                        float dB = t2Y0 - y;
                        float dT = y - t2Y1;

                        // Normalized progress from Tier 1 outer ridge (0) to Tier 2 inner edge (1)
                        float progX = Mathf.Max(dL / Mathf.Max(1f, t2X0 - t1X0), dR / Mathf.Max(1f, t1X1 - t2X1));
                        float progY = Mathf.Max(dB / Mathf.Max(1f, t2Y0 - t1Y0), dT / Mathf.Max(1f, t1Y1 - t2Y1));
                        float tOuterToInner = 1f - Mathf.Clamp01(Mathf.Max(progX, progY)); // 0 outer -> 1 inner

                        float maxSide = Mathf.Max(Mathf.Max(dL, dR), Mathf.Max(dB, dT));
                        Color slopeCol;
                        if (Mathf.Abs(dT - maxSide) < 0.01f)
                            slopeCol = Color.Lerp(slopeTopOuter, slopeTopInner, tOuterToInner);
                        else if (Mathf.Abs(dB - maxSide) < 0.01f)
                            slopeCol = Color.Lerp(slopeBotOuter, slopeBotInner, tOuterToInner);
                        else if (Mathf.Abs(dL - maxSide) < 0.01f)
                            slopeCol = Color.Lerp(slopeLeftOuter, slopeLeftInner, tOuterToInner);
                        else
                            slopeCol = Color.Lerp(slopeRightOuter, slopeRightInner, tOuterToInner);

                        // Subtle 45-degree miter corner parting crease
                        float nearCornerDiag = 999f;
                        if (dL > 0f && dT > 0f) nearCornerDiag = Mathf.Abs(dL - dT);
                        else if (dR > 0f && dT > 0f) nearCornerDiag = Mathf.Abs(dR - dT);
                        else if (dL > 0f && dB > 0f) nearCornerDiag = Mathf.Abs(dL - dB);
                        else if (dR > 0f && dB > 0f) nearCornerDiag = Mathf.Abs(dR - dB);
                        if (nearCornerDiag < 1.6f)
                            slopeCol *= Mathf.Lerp(0.84f, 1f, nearCornerDiag / 1.6f);

                        // Crisp outer bevel crest highlight / shadow
                        if (tOuterToInner < 0.09f)
                        {
                            float crest = 1f - tOuterToInner / 0.09f;
                            if (Mathf.Abs(dB - maxSide) < 0.01f || Mathf.Abs(dR - maxSide) < 0.01f)
                                slopeCol = Color.Lerp(slopeCol, outerHi, crest * 0.55f);
                            else
                                slopeCol = Color.Lerp(slopeCol, HexCol("#524B3E"), crest * 0.48f);
                        }

                        col = slopeCol;
                    }

                    // 3) Tier 2 deep recessed CRT cavity (168..1752 x 112..1016)
                    if (inTier2 && holeSdf > -1.2f)
                    {
                        float cavityDepth = Mathf.Clamp01(1f - holeSdf / 24f); // 0 outer rim -> 1 right at glass
                        col = Color.Lerp(recessOuter, recessMid, Mathf.Clamp01(cavityDepth * 1.4f));
                        col = Color.Lerp(col, recessDeep, Mathf.Clamp01((cavityDepth - 0.55f) / 0.45f));

                        // Stronger overhang shadow along top and left recessed inner walls
                        if (y > cutY1 - 4) col *= 0.62f;
                        else if (x < cutX0 + 4) col *= 0.78f;
                        else if (y < cutY0 + 4) col = Color.Lerp(col, HexCol("#635B4C"), 0.25f);

                        // Soft P1 phosphor green bounce glow hugging the glass edge!
                        float glow = Mathf.Exp(-Mathf.Max(0f, holeSdf) * 0.11f) * 0.42f;
                        col = Color.Lerp(col, phosphorBounce, glow);
                    }

                    // 4) Side 3D louvered cooling vents (left: 36..118, right: 1802..1884, y: 160..950)
                    bool inLeftVent = (x >= 36 && x <= 118 && y >= 160 && y <= 950);
                    bool inRightVent = (x >= 1802 && x <= 1884 && y >= 160 && y <= 950);
                    if (inLeftVent || inRightVent)
                    {
                        int slotY = (y - 160) % 20;
                        if (slotY < 3)
                            col = ventDark; // upper deep cavity shadow
                        else if (slotY < 8)
                            col = Color.Lerp(ventDark, ventMid, (slotY - 3) / 5f);
                        else if (slotY == 8 || slotY == 9)
                            col = ventLip; // crisp lit lower lip!
                    }

                    // Top subtle 3D short cooling vents (x: 260..1660, y: 1050..1066 -> inside 1044..1080 header!)
                    if (x >= 260 && x <= 1660 && y >= 1050 && y <= 1066)
                    {
                        int slotX = (x - 260) % 28;
                        if (slotX < 12)
                        {
                            if (y >= 1063) col = ventDark;
                            else if (y >= 1054) col = Color.Lerp(ventMid, ventDark, (y - 1054) / 9f);
                            else if (y >= 1051) col = ventLip;
                        }
                    }

                    // 5) Bottom 132px sculpted control chin (y = 0..132)
                    // Left deeply recessed brushed metallic badge plate (x=192..492, y=26..72)
                    if (x >= 190 && x <= 494 && y >= 24 && y <= 74)
                    {
                        if (x >= 192 && x <= 492 && y >= 26 && y <= 72)
                        {
                            float brush = (Hash21(x / 6, y) - 0.5f) * 0.03f;
                            col = badgeBg + new Color(brush, brush, brush, 0f);
                            if (y >= 70 || x <= 194) col *= 0.65f;
                        }
                        else
                        {
                            // Inner bevel walls: dark top/left, bright bottom/right
                            col = (y > 49 && x < 490) || x < 192 ? HexCol("#433D32") : outerHi;
                        }
                    }

                    // Center sticky note key-hint strip with drop shadow + tape ends (x=688..1232, y=24..74)
                    if (x >= 686 && x <= 1236 && y >= 20 && y <= 75)
                    {
                        if (x >= 688 && x <= 1232 && y >= 24 && y <= 74)
                        {
                            col = notePaper;
                            // Slight warm paper top-to-bottom curve
                            col *= Mathf.Lerp(0.95f, 1.02f, (y - 24) / 50f);
                            // Translucent masking tape edges
                            if (x < 706 || x > 1214)
                                col = Color.Lerp(col, HexCol("#DFD6B8"), 0.65f);
                            if (y == 24 || y == 74) col *= 0.90f;
                        }
                        else
                        {
                            // Soft 3px plastic drop shadow underneath sticky note
                            float sh = (y < 24 && x >= 690) ? 0.24f : 0.14f;
                            col = Color.Lerp(col, HexCol("#2F2A21"), sh);
                        }
                    }

                    // Right 3D rotary knobs: Contrast (1430, 49) & Brightness (1502, 49), radius 20
                    Draw3DKnob(ref col, x, y, 1430f, 49f, 20f, -0.55f);
                    Draw3DKnob(ref col, x, y, 1502f, 49f, 20f, 0.35f);

                    // Concave circular LED bezel socket (1574, 49), radius 13
                    {
                        float dLed = Vector2.Distance(new Vector2(x, y), new Vector2(1574f, 49f));
                        if (dLed <= 13.5f)
                        {
                            float dx = x - 1574f;
                            float dy = y - 49f;
                            if (dLed >= 9.5f)
                                col = (dy > dx * 0.4f) ? HexCol("#3E392F") : HexCol("#DFD8C6");
                            else
                                col = HexCol("#14120F"); // deep reflective bowl behind live PowerLED
                        }
                    }

                    // Raised 3D physical power / degauss switch (x=1618..1722, y=28..70)
                    if (x >= 1614 && x <= 1726 && y >= 24 && y <= 74)
                    {
                        if (x >= 1620 && x <= 1720 && y >= 30 && y <= 68)
                        {
                            // Raised button cap face
                            float bGrad = (y - 30f) / 38f * 0.65f + (1f - (x - 1620f) / 100f) * 0.35f;
                            col = Color.Lerp(HexCol("#B4AB97"), HexCol("#E6DFCE"), bGrad);
                            if (y >= 65 || x <= 1623) col = Color.Lerp(col, outerHi, 0.55f);
                            else if (y <= 32 || x >= 1717) col = Color.Lerp(col, HexCol("#6E6655"), 0.65f);
                        }
                        else if (x >= 1616 && x <= 1724 && y >= 26 && y <= 72)
                        {
                            // Deep dark switch slot perimeter
                            col = HexCol("#38332A");
                        }
                        else
                        {
                            // Outer housing recess lip
                            col = (y > 49) ? HexCol("#6B6353") : outerHi;
                        }
                    }

                    // Anti-aliased inner glass cutout edge
                    float alpha = 1f;
                    if (holeSdf < 1.6f)
                    {
                        alpha = Mathf.Clamp01((holeSdf + 1.2f) / 2.8f);
                    }

                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);
                    col.a = alpha;
                    pixels[y * W + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            string full = Path.Combine(Directory.GetCurrentDirectory(), BezelPath.Replace('/', Path.DirectorySeparatorChar));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(BezelPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(BezelPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
        }

        private static void Draw3DKnob(ref Color col, int x, int y, float cx, float cy, float radius, float tickAngle)
        {
            float dx = x - cx;
            float dy = y - cy;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d > radius + 4.5f) return;

            if (d > radius + 1.5f)
            {
                // Outer recessed well bevel
                col = (dy > dx * 0.4f) ? HexCol("#4B4539") : HexCol("#DFD8C6");
            }
            else if (d > radius - 1.5f)
            {
                // Deep dark groove ring & bottom cast shadow
                col = (dy < 0f && dx > -4f) ? HexCol("#26221B") : HexCol("#3E382E");
            }
            else
            {
                // Cylindrical knob cap with strong top-left directional highlight
                float nd = d / radius;
                float lit = Mathf.Clamp01(0.55f + (dy / radius) * 0.42f - (dx / radius) * 0.34f);
                col = Color.Lerp(HexCol("#7E7664"), HexCol("#ECE6D7"), lit);
                if (nd > 0.78f)
                    col = Color.Lerp(col, HexCol("#595243"), (nd - 0.78f) / 0.22f * 0.45f);

                // Engraved dial indicator notch
                float tx = Mathf.Sin(tickAngle);
                float ty = Mathf.Cos(tickAngle);
                float proj = dx * tx + dy * ty;
                float perp = Mathf.Abs(dx * (-ty) + dy * tx);
                if (proj > radius * 0.20f && proj < radius * 0.78f && perp < 1.8f)
                    col = HexCol("#2E2920");
            }
        }

        private static Color HexCol(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c)) return c;
            return RetroPalette.BezelMid;
        }

        private static float RoundedBoxSDF(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - bx + r;
            float qy = Mathf.Abs(py) - by + r;
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - r;
        }

        private static float Hash21(int x, int y)
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0x00FFFFFF) / 16777215f;
        }

        // ============================================================
        // 7. CRT RENDER TEXTURE (exact 16:9 768x432) & MATERIAL
        // ============================================================
        private static void GenerateCrtRenderTargetAndMaterial()
        {
            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RenderTexPath);
            if (rt != null && (rt.width != RenderTexWidth || rt.height != RenderTexHeight))
            {
                AssetDatabase.DeleteAsset(RenderTexPath);
                rt = null;
            }

            if (rt == null)
            {
                rt = new RenderTexture(RenderTexWidth, RenderTexHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "CRT_RenderTexture",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    antiAliasing = 1,
                    useMipMap = false
                };
                AssetDatabase.CreateAsset(rt, RenderTexPath);
            }
            else
            {
                rt.filterMode = FilterMode.Point;
                if (!rt.IsCreated())
                {
                    rt.antiAliasing = 1;
                    rt.useMipMap = false;
                }
                EditorUtility.SetDirty(rt);
            }

            Shader crtShader = Shader.Find("Phosphor94/CRTMonitorScreen");
            if (crtShader == null)
            {
                Debug.LogError("[Phosphor94] Shader 'Phosphor94/CRTMonitorScreen' not found!");
                return;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CrtMatPath);
            if (mat == null)
            {
                mat = new Material(crtShader);
                AssetDatabase.CreateAsset(mat, CrtMatPath);
            }
            else
            {
                mat.shader = crtShader;
            }

            mat.SetTexture("_MainTex", rt);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Curvature", 0.055f);
            mat.SetFloat("_CornerRadius", 0.040f);
            mat.SetFloat("_ScanlineStrength", 0.24f);
            mat.SetFloat("_ScanlineCount", 216f);
            mat.SetFloat("_PhosphorMask", 0.07f);
            mat.SetFloat("_GlowStrength", 0.28f);
            mat.SetFloat("_VignetteStrength", 0.24f);
            mat.SetFloat("_GlassGlare", 0.028f);
            mat.SetFloat("_GlitchIntensity", 0f);
            mat.SetFloat("_RedFlash", 0f);
            mat.SetFloat("_BootExpand", 1f);
            mat.SetFloat("_Degauss", 0f);
            EditorUtility.SetDirty(mat);
        }

        private static void GenerateTiledUnlitMaterial()
        {
            Shader tiledShader = Shader.Find("Phosphor94/TiledUnlit");
            if (tiledShader == null)
            {
                Debug.LogError("[Phosphor94] Shader 'Phosphor94/TiledUnlit' not found!");
                return;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(TiledMatPath);
            if (mat == null)
            {
                mat = new Material(tiledShader);
                AssetDatabase.CreateAsset(mat, TiledMatPath);
            }
            else
            {
                mat.shader = tiledShader;
            }
            mat.color = Color.white;
            EditorUtility.SetDirty(mat);
        }
    }
}
