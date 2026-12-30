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
        public const string CjkFontAssetPath = "Assets/Art/Fonts/FusionPixel12_zh_hans.ttf";

        [MenuItem("Phosphor94/Generate All Retro Assets")]
        public static void GenerateAllAssets()
        {
            EnsureDir(ArtRoot);
            EnsureDir(SpritesDir);
            EnsureDir(FontsDir);

            GenerateDosFont8x8();
            ConfigureChinesePixelFont();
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

        // ============================================================
        // 1b. FUSION PIXEL 12PX MONOSPACED ZH_HANS (HINTED RASTER)
        // ============================================================
        [MenuItem("Phosphor94/Configure Chinese Pixel Font")]
        public static void ConfigureChinesePixelFont()
        {
            AssetDatabase.ImportAsset(CjkFontAssetPath, ImportAssetOptions.ForceSynchronousImport);
            TrueTypeFontImporter importer = AssetImporter.GetAtPath(CjkFontAssetPath) as TrueTypeFontImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[Phosphor94] Chinese pixel font importer not found at '{CjkFontAssetPath}'.");
                return;
            }

            importer.fontRenderingMode = FontRenderingMode.HintedRaster;
            importer.includeFontData = true;
            importer.fontTextureCase = FontTextureCase.Dynamic;
            importer.fontSize = 12;
            importer.SaveAndReimport();

            Font cjkFont = AssetDatabase.LoadAssetAtPath<Font>(CjkFontAssetPath);
            if (cjkFont != null && cjkFont.material != null && cjkFont.material.mainTexture != null)
            {
                cjkFont.material.mainTexture.filterMode = FilterMode.Point;
                EditorUtility.SetDirty(cjkFont.material);
            }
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

            // ============================================================
            // MAINFRAME CHASE BOSS — GIANT SPLIT-SKULL MECH SKELETON KIT
            // (Native ~1.65x scale at 16 PPU, facing RIGHT +X:
            //  giant hunched armored ribcage torso + diagonally cracked half-bone /
            //  half-exposed-mainframe-mech skull + heavy bone-steel hydraulic claw arms)
            // Strict warm ivory bone + charcoal steel + brass + copper + crimson + amber
            // (ZERO cyan/teal!)
            // ============================================================
            Color boneHighlight  = HexCol("#F6EED8");
            Color boneBright     = HexCol("#EAE0C4");
            Color boneMain       = HexCol("#C9BC9C");
            Color boneMid        = HexCol("#8F846A");
            Color boneDark       = HexCol("#524C3C");
            Color boneDeep       = HexCol("#26241C");

            Color steelHighlight = HexCol("#B8B4A2");
            Color steelLight     = HexCol("#848377");
            Color steelMid       = HexCol("#56574E");
            Color steelDark      = HexCol("#33352F");
            Color steelDeep      = HexCol("#1B1D19");
            Color brassBright    = HexCol("#E2AD48");
            Color brassMid       = HexCol("#A87328");
            Color copperWire     = HexCol("#8C471A");

            Color backShell      = HexCol("#1A1E16");
            Color outline        = HexCol("#070B07");
            Color socketBlack    = HexCol("#020502");

            Color deadBoneHi     = HexCol("#6E6A5C");
            Color deadBoneMain   = HexCol("#4A483E");
            Color deadBoneDark   = HexCol("#2A2922");
            Color deadSteelLight = HexCol("#52534B");
            Color deadSteelMid   = HexCol("#363731");
            Color deadSteelDark  = HexCol("#1D1E1A");

            void DrawThickLine(Texture2D tex, int x0, int y0, int x1, int y1, int thickness, Color col)
            {
                int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
                int half = thickness / 2;
                for (int s = 0; s <= steps; s++)
                {
                    float u = s / (float)steps;
                    int cx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, u));
                    int cy = Mathf.RoundToInt(Mathf.Lerp(y0, y1, u));
                    FillRect(tex, cx - half, cy - half, thickness, thickness, col);
                }
            }

            void DrawDisc(Texture2D tex, int cx, int cy, float radius, Color col)
            {
                int r = Mathf.CeilToInt(radius);
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy <= radius * radius)
                            SetPx(tex, cx + dx, cy + dy, col);
                    }
                }
            }

            void DrawDiscOutlineOnly(Texture2D tex, int cx, int cy, float outerR, float innerR, Color col)
            {
                int r = Mathf.CeilToInt(outerR);
                float o2 = outerR * outerR;
                float i2 = innerR * innerR;
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        float d2 = dx * dx + dy * dy;
                        if (d2 <= o2 && d2 >= i2)
                            SetPx(tex, cx + dx, cy + dy, col);
                    }
                }
            }

            void DrawQuadCurve(Texture2D tex, float x0, float y0, float x1, float y1, float x2, float y2, int steps, int thickness, Color col)
            {
                int half = thickness / 2;
                for (int s = 0; s <= steps; s++)
                {
                    float u = s / (float)steps;
                    float inv = 1f - u;
                    int cx = Mathf.RoundToInt(inv * inv * x0 + 2f * inv * u * x1 + u * u * x2);
                    int cy = Mathf.RoundToInt(inv * inv * y0 + 2f * inv * u * y1 + u * u * y2);
                    FillRect(tex, cx - half, cy - half, thickness, thickness, col);
                }
            }

            void DrawBrassGear(Texture2D tex, int cx, int cy, float outerR, int teeth, Color toothCol, Color bodyCol, Color holeCol)
            {
                int r = Mathf.CeilToInt(outerR + 1f);
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d <= outerR - 1.2f)
                        {
                            SetPx(tex, cx + dx, cy + dy, d <= 1.2f ? holeCol : (dy < 0 ? toothCol : bodyCol));
                        }
                        else if (d <= outerR + 0.35f)
                        {
                            float ang = Mathf.Atan2(dy, dx);
                            float phase = (ang + Mathf.PI) / (Mathf.PI * 2f) * teeth;
                            if (Mathf.Repeat(phase, 1f) < 0.48f)
                                SetPx(tex, cx + dx, cy + dy, dy < 0 ? toothCol : bodyCol);
                        }
                    }
                }
                SetPx(tex, cx, cy, holeCol);
            }

            void DrawTailStub(Texture2D tex, int x0, int y0, int x1, int y1, Color sheath, Color hi, bool isDead, bool isPowerDown)
            {
                DrawThickLine(tex, x0, y0, x1, y1, 5, outline);
                DrawThickLine(tex, x0, y0, x1, y1, 3, sheath);
                DrawThickLine(tex, x0, y0 - 1, x1, y1 - 1, 1, isDead ? deadSteelMid : Color.Lerp(sheath, hi, 0.55f));
                FillRect(tex, x0 - 1, y0 - 1, 2, 2, isDead ? deadBoneMain : hi);
                if (isPowerDown)
                {
                    FillRect(tex, x0 - 2, y0 - 2, 3, 2, amberBright);
                    SetPx(tex, x0 - 2, y0 - 3, red);
                    SetPx(tex, x0 + 1, y0 - 2, red);
                }
            }

            // Helper: imposing hunched back upper contour Y(x) for torso 152x92 (ground yTop=90, peak yTop=7)
            int GetTorsoTopY(int x)
            {
                if (x <= 6) return 89;
                if (x <= 24)
                {
                    float u = (x - 6) / 18f;
                    return Mathf.RoundToInt(Mathf.Lerp(89f, 42f, Mathf.Pow(u, 0.82f)));
                }
                if (x <= 64)
                {
                    float u = (x - 24) / 40f;
                    float s = 1f - (1f - u) * (1f - u);
                    return Mathf.RoundToInt(Mathf.Lerp(42f, 7f, s));
                }
                if (x <= 74)
                {
                    float u = (x - 64) / 10f;
                    return Mathf.RoundToInt(Mathf.Lerp(7f, 8f, u));
                }
                if (x <= 118)
                {
                    float u = (x - 74) / 44f;
                    float s = u * u * 0.78f + u * 0.22f;
                    return Mathf.RoundToInt(Mathf.Lerp(8f, 34f, s));
                }
                if (x <= 134)
                {
                    float u = (x - 118) / 16f;
                    return Mathf.RoundToInt(Mathf.Lerp(34f, 52f, u));
                }
                return 89;
            }

            // Helper: organic jagged diagonal cranial crack from (36, 5) down-right to (72, 84)
            int GetSkullSplitX(int y)
            {
                float baseX = Mathf.Lerp(36f, 72f, Mathf.Clamp01((y - 5f) / 79f));
                int band = Mathf.Clamp((y - 5) / 5, 0, 16);
                int[] jag = { 0, -2, 1, 2, -1, 2, 1, 1, -2, 2, 1, -1, 2, 1, -1, 1, 0 };
                return Mathf.RoundToInt(baseX) + jag[band];
            }

            // ------------------------------------------------------------
            // 1. GIANT HUNCHED MECH-SKELETON TORSO (152x92, 16 PPU, pivot bottom-center 0.5, 0.0 -> 76, 92)
            // ------------------------------------------------------------
            for (int variant = 0; variant < 4; variant++)
            {
                bool isFrame1 = (variant == 1);
                bool isPowerDown = (variant == 2);
                bool isDead = (variant == 3);
                string fileName = variant switch
                {
                    0 => "Sprite_BossTorso0",
                    1 => "Sprite_BossTorso1",
                    2 => "Sprite_BossTorsoPowerDown",
                    _ => "Sprite_BossTorsoDead"
                };

                const int tw = 152;
                const int th = 92;
                Texture2D t = CreateBlank(tw, th, Color.clear);

                Color ribHi    = isDead ? deadBoneMain : boneMid;
                Color ribMain  = isDead ? deadBoneDark : boneDark;
                Color ribDark  = isDead ? boneDeep : HexCol("#353226");
                Color spHi     = isDead ? deadSteelLight : steelLight;
                Color spMain   = isDead ? deadSteelMid : steelMid;
                Color spDark   = isDead ? deadSteelDark : steelDark;
                Color sHi      = isDead ? deadSteelLight : steelHighlight;
                Color sLight   = isDead ? deadSteelLight : steelLight;
                Color sMid     = isDead ? deadSteelMid : steelMid;
                Color sDark    = isDead ? deadSteelDark : steelDark;
                Color sDeep    = isDead ? socketBlack : steelDeep;
                Color bBr      = isDead ? deadBoneMain : brassBright;
                Color bMd      = isDead ? deadBoneDark : brassMid;
                Color cabRed   = isDead ? deadBoneDark : redDark;
                Color cabCop   = isDead ? deadBoneDark : copperWire;
                Color cabAmber = isDead ? deadBoneDark : HexCol("#8A5818");

                // ---- 4 heavy severed trailing cable stubs at tail (px=2..16, yTop=70..89) ----
                DrawTailStub(t, 2, 87, 16, 85, cabRed, red, isDead, isPowerDown);
                DrawTailStub(t, 3, 81, 15, 79, cabCop, amber, isDead, isPowerDown);
                DrawTailStub(t, 5, 75, 16, 74, sDark, sLight, isDead, isPowerDown);
                DrawTailStub(t, 6, 70, 15, 70, cabAmber, amberBright, isDead, isPowerDown);

                // ---- Main imposing arched torso cavity (ground yTop=90, x=6..134) ----
                for (int x = 6; x <= 134; x++)
                {
                    int topY = GetTorsoTopY(x);
                    int botY = 90;
                    if (topY > botY) continue;

                    for (int y = topY; y <= botY; y++)
                    {
                        if (x <= 7 || x >= 133 || y <= topY + 1 || y >= 89)
                            SetPx(t, x, y, outline);
                        else if (y <= topY + 6)
                            SetPx(t, x, y, backShell);
                        else if (y <= topY + 11 && ((x + y) & 1) == 0)
                            SetPx(t, x, y, sDeep);
                        else
                            SetPx(t, x, y, socketBlack);
                    }
                }

                // Internal horizontal copper & dark crimson hydraulic pipes glimpsed behind ribs
                DrawThickLine(t, 24, 46, 112, 54, 4, outline);
                DrawThickLine(t, 24, 46, 112, 54, 2, cabCop);
                DrawThickLine(t, 20, 68, 108, 74, 4, outline);
                DrawThickLine(t, 20, 68, 108, 74, 2, cabRed);
                // Vertical internal structural beams
                FillRect(t, 36, 30, 3, 56, sDeep);
                FillRect(t, 92, 24, 3, 62, sDeep);

                // ---- Heavy armored keel along floor (yTop=85..90) ----
                FillRect(t, 10, 85, 118, 5, outline);
                FillRect(t, 12, 86, 114, 3, sDark);
                FillRect(t, 14, 86, 110, 1, sMid);
                for (int kx = 18; kx <= 118; kx += 12)
                {
                    FillRect(t, kx, 87, 2, 2, sDeep);
                    SetPx(t, kx, 87, isDead ? deadSteelMid : bMd);
                }

                // ---- Deep-cavity mechanical reactor furnace core (center px=72, yTop=52 -> local (-0.25, 2.50)) ----
                const int reacX = 72;
                const int reacY = 52;
                DrawDisc(t, reacX, reacY, 22.5f, outline);
                DrawDisc(t, reacX, reacY, 21.0f, sDark);
                DrawDiscOutlineOnly(t, reacX, reacY, 21.0f, 18.0f, sMid);
                DrawDiscOutlineOnly(t, reacX, reacY, 21.0f, 19.6f, sLight);
                // 4 radial heat-sink vents around reactor housing
                FillRect(t, reacX - 2, reacY - 22, 4, 5, outline);
                FillRect(t, reacX - 2, reacY + 17, 4, 5, outline);
                FillRect(t, reacX - 22, reacY - 2, 5, 4, outline);
                FillRect(t, reacX + 17, reacY - 2, 5, 4, outline);
                // Housing rivets (8 around ring)
                int[] rvDx = { -14, 0, 14, 19, 14, 0, -14, -19 };
                int[] rvDy = { -14, -19, -14, 0, 14, 19, 14, 0 };
                for (int ri = 0; ri < rvDx.Length; ri++)
                {
                    SetPx(t, reacX + rvDx[ri], reacY + rvDy[ri], isDead ? deadSteelDark : bBr);
                }

                if (!isDead)
                {
                    float rOut = isFrame1 ? 20.0f : 18.0f;
                    float rMid = isFrame1 ? 14.5f : 13.0f;
                    float rHot = isFrame1 ? 8.0f : 6.5f;
                    DrawDisc(t, reacX, reacY, 18.5f, socketBlack);
                    DrawDisc(t, reacX, reacY, rOut * 0.90f, redDark);
                    DrawDisc(t, reacX, reacY, rMid, isPowerDown ? amber : red);
                    DrawDisc(t, reacX, reacY, rHot, isPowerDown ? amberBright : amber);
                    if (isFrame1 || isPowerDown)
                        DrawDisc(t, reacX, reacY, 4.0f, amberBright);
                }
                else
                {
                    DrawDisc(t, reacX, reacY, 17.5f, sDeep);
                    DrawDisc(t, reacX, reacY, 13.0f, socketBlack);
                    DrawThickLine(t, reacX - 12, reacY - 11, reacX + 12, reacY + 11, 2, deadSteelDark);
                    DrawThickLine(t, reacX + 10, reacY - 12, reacX - 10, reacY + 12, 1, deadSteelMid);
                    DrawThickLine(t, reacX, reacY - 16, reacX - 4, reacY + 16, 1, deadSteelDark);
                }
                // 2 dark steel vertical prison cage bars across reactor core
                FillRect(t, reacX - 8, reacY - 18, 4, 36, outline);
                FillRect(t, reacX - 7, reacY - 17, 2, 34, sDark);
                FillRect(t, reacX - 7, reacY - 17, 1, 34, sMid);
                FillRect(t, reacX + 4, reacY - 18, 4, 36, outline);
                FillRect(t, reacX + 5, reacY - 17, 2, 34, sDark);
                FillRect(t, reacX + 5, reacY - 17, 1, 34, sMid);

                // ---- 7 heavy arched bone-steel ribs sweeping down to keel ----
                int[] ribTopX = { 22, 34, 47, 61, 75, 89, 102 };
                int[] ribBotX = { 17, 29, 43, 58, 74, 90, 104 };
                int[] ribCtrlDx = { -8, -9, -8, -6, -4, -3, -2 };
                for (int ri = 0; ri < ribTopX.Length; ri++)
                {
                    int tx = ribTopX[ri];
                    int ty = GetTorsoTopY(tx) + 4;
                    int bx = ribBotX[ri];
                    int by = 86;
                    int cx = (tx + bx) / 2 + ribCtrlDx[ri];
                    int cy = (ty + by) / 2;

                    DrawQuadCurve(t, tx, ty, cx, cy, bx, by, 40, 7, outline);
                    DrawQuadCurve(t, tx, ty, cx, cy, bx, by, 40, 5, ribMain);
                    // Metallic / bone rim highlight on leading curve
                    DrawQuadCurve(t, tx - 1, ty, cx - 1, cy, bx - 1, by - 1, 36, 1, ribHi);
                    // Slight inner bevel shadow
                    DrawQuadCurve(t, tx + 1, ty, cx + 1, cy, bx + 1, by - 1, 36, 1, ribDark);
                    // Brass steel clamp strap mid-rib
                    FillRect(t, cx - 3, cy - 2, 7, 4, outline);
                    FillRect(t, cx - 2, cy - 1, 5, 2, sMid);
                    SetPx(t, cx, cy - 1, bMd);
                    // Riveted keel anchor pedestal
                    FillRect(t, bx - 3, 83, 7, 6, outline);
                    FillRect(t, bx - 2, 84, 5, 4, sMid);
                    SetPx(t, bx - 1, 85, bBr);
                    SetPx(t, bx + 1, 85, bMd);
                }

                // ---- Heavy armored mechanical neck coupling (right flank px=106..132, yTop=36..86) ----
                for (int y = 36; y <= 86; y++)
                {
                    int xL = 106 + (y < 54 ? (54 - y) / 3 : 0);
                    int w = 132 - xL;
                    if (w > 0) FillRect(t, xL, y, w, 1, backShell);
                }
                // Horizontal segmented iron neck rings
                for (int ny = 42; ny <= 78; ny += 7)
                {
                    FillRect(t, 108, ny, 22, 5, outline);
                    FillRect(t, 109, ny + 1, 20, 3, sDark);
                    FillRect(t, 110, ny + 1, 18, 1, sLight);
                    SetPx(t, 112, ny + 2, bMd);
                    SetPx(t, 126, ny + 2, bMd);
                }
                // Diagonal hydraulic neck piston strut
                DrawThickLine(t, 106, 74, 128, 44, 5, outline);
                DrawThickLine(t, 106, 74, 128, 44, 3, sMid);
                DrawThickLine(t, 108, 71, 126, 47, 1, sHi);
                // Crimson power conduit feeding up into the skull
                DrawThickLine(t, 110, 62, 130, 50, 3, outline);
                DrawThickLine(t, 110, 62, 130, 50, 1, isDead ? deadBoneDark : red);

                // ---- Menacing segmented dorsal spine armor + rear-swept metal bone spikes ----
                for (int x = 10; x <= 122; x++)
                {
                    int vy = GetTorsoTopY(x);
                    FillRect(t, x, vy - 1, 1, 8, outline);
                    FillRect(t, x, vy, 1, 6, spMain);
                    FillRect(t, x, vy, 1, 2, spHi);
                    SetPx(t, x, vy + 5, spDark);
                }
                int[] spX = { 18, 28, 39, 50, 61, 73, 85, 97, 109, 118 };
                for (int i = 0; i < spX.Length; i++)
                {
                    int vx = spX[i];
                    int vy = GetTorsoTopY(vx);
                    // Segment joint seam
                    FillRect(t, vx, vy + 1, 1, 5, spDark);
                    // Sharp predator triangular dorsal metal-bone blade (wide integrated base -> 1px razor tip!)
                    int spikeLen = (i >= 2 && i <= 6) ? 7 : 5;
                    int baseL = vx - 3;
                    int baseR = vx + 5;
                    int baseY = vy + 1;
                    int tipX = vx - 7;
                    int tipY = vy - spikeLen;
                    for (int row = 0; row <= spikeLen; row++)
                    {
                        float f = row / (float)spikeLen;
                        int yRow = baseY - row;
                        int xL = Mathf.RoundToInt(Mathf.Lerp(baseL, tipX, f));
                        int xR = Mathf.RoundToInt(Mathf.Lerp(baseR, tipX, f));
                        if (xR < xL) xR = xL;
                        for (int px = xL; px <= xR; px++)
                        {
                            Color sc;
                            if (row == spikeLen)
                                sc = isDead ? deadBoneMain : boneHighlight;
                            else if (px == xR)
                                sc = isDead ? deadBoneMain : (row >= spikeLen - 2 ? boneHighlight : ribHi);
                            else if (px == xL)
                                sc = outline;
                            else if (px == xR - 1)
                                sc = spHi;
                            else
                                sc = (px <= (xL + xR) / 2) ? spDark : ribMain;
                            SetPx(t, px, yRow, sc);
                        }
                    }
                    // Warning slit glowing crimson/amber inside armor node
                    if (!isDead && (i == 2 || i == 4 || i == 6 || i == 8))
                    {
                        Color slitCol = (isFrame1 || isPowerDown) ? amberBright : red;
                        FillRect(t, vx + 2, vy + 3, 4, 1, slitCol);
                    }
                    else
                    {
                        FillRect(t, vx + 2, vy + 3, 4, 1, socketBlack);
                    }
                }

                // ---- Rear-lowered heavy armored near-side shoulder socket (px=54, yTop=74 -> local (-1.375, 1.125)) ----
                const int shX = 54;
                const int shY = 74;
                DrawDisc(t, shX, shY, 10.2f, outline);
                DrawDisc(t, shX, shY, 9.0f, sDark);
                DrawDiscOutlineOnly(t, shX, shY, 9.0f, 6.2f, sMid);
                DrawDiscOutlineOnly(t, shX, shY, 8.8f, 7.6f, sLight);
                DrawDisc(t, shX, shY, 5.4f, socketBlack);
                DrawDiscOutlineOnly(t, shX, shY, 6.4f, 5.1f, bMd);
                // 4 corner brass mounting bolts around socket
                SetPx(t, shX - 6, shY - 6, bBr); SetPx(t, shX + 6, shY - 6, bBr);
                SetPx(t, shX - 6, shY + 6, bMd); SetPx(t, shX + 6, shY + 6, bMd);
                SetPx(t, shX - 2, shY - 8, sHi);

                // ---- PowerDown short-circuit arcs / Dead hull cracks ----
                if (isPowerDown)
                {
                    DrawThickLine(t, 42, 42, 55, 56, 1, amberBright);
                    DrawThickLine(t, 55, 56, 48, 72, 1, red);
                    DrawThickLine(t, 70, 32, 86, 48, 1, amberBright);
                    DrawThickLine(t, 86, 48, 78, 68, 1, red);
                    DrawThickLine(t, 92, 56, 108, 66, 1, amberBright);
                    FillRect(t, 62, 26, 3, 3, amberBright);
                    FillRect(t, 88, 64, 3, 2, red);
                    FillRect(t, 46, 70, 2, 3, amberBright);
                }
                else if (isDead)
                {
                    DrawThickLine(t, 36, 30, 48, 48, 1, socketBlack);
                    DrawThickLine(t, 82, 28, 92, 44, 1, socketBlack);
                    DrawThickLine(t, 28, 62, 40, 76, 1, socketBlack);
                    DrawThickLine(t, 98, 52, 110, 70, 1, socketBlack);
                    FillRect(t, 52, 68, 6, 3, sDeep);
                }

                ApplyPixelOutline(t, outline);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{fileName}.png", true, 16f, new Vector2(0.5f, 0.0f));
            }

            // ------------------------------------------------------------
            // 2. GIANT DIAGONALLY SPLIT HALF-BONE / HALF-MECH SKULL
            //    (104x100, 16 PPU, pivot 0.5, 0.22 -> px=52, yTop=78)
            //    Left/Lower = sculpted ivory skull bone with angry brow & crimson eye socket
            //    Right/Upper = recessed exposed mainframe brain tubes, brass gears,
            //                  optic targeting lens eye, hydraulic cheek & steel fangs!
            // ------------------------------------------------------------
            void BuildSkullUpperTexture(Texture2D t, bool isPowerDown, bool isDead)
            {
                Color bHi    = isDead ? deadBoneHi : boneHighlight;
                Color bBr    = isDead ? deadBoneHi : boneBright;
                Color bMain  = isDead ? deadBoneMain : boneMain;
                Color bMid   = isDead ? deadBoneDark : boneMid;
                Color bDark  = isDead ? boneDeep : boneDark;
                Color bDeep  = isDead ? socketBlack : boneDeep;

                Color sHi    = isDead ? deadSteelLight : steelHighlight;
                Color sLight = isDead ? deadSteelLight : steelLight;
                Color sMid   = isDead ? deadSteelMid : steelMid;
                Color sDark  = isDead ? deadSteelDark : steelDark;
                Color sDeep  = isDead ? socketBlack : steelDeep;
                Color brBr   = isDead ? deadBoneMain : brassBright;
                Color brMd   = isDead ? deadBoneDark : brassMid;
                Color cop    = isDead ? deadBoneDark : copperWire;

                // Outer 3/4 right-facing aggressive skull bounds by row (yTop=4..64)
                void GetSkullRowBounds(int y, out int xL, out int xR)
                {
                    if (y <= 27)
                    {
                        float dy = (27f - y) / 23.6f;
                        float curve = Mathf.Sqrt(Mathf.Max(0f, 1f - dy * dy * 0.96f));
                        xL = Mathf.RoundToInt(51f - curve * 39f);
                        xR = Mathf.RoundToInt(51f + curve * 39f);
                    }
                    else if (y <= 37)
                    {
                        // Heavy forward-jutting angry brow ridge!
                        xL = 11;
                        xR = 91;
                    }
                    else if (y <= 46)
                    {
                        // Deep carved temple recess
                        float u = (y - 37) / 9f;
                        xL = Mathf.RoundToInt(Mathf.Lerp(13f, 16f, u));
                        xR = (y >= 40 && y <= 44) ? 87 : 88;
                    }
                    else if (y <= 57)
                    {
                        // Sharp protruding cheekbones
                        float u = (y - 46) / 11f;
                        xL = Mathf.RoundToInt(Mathf.Lerp(16f, 22f, u));
                        xR = (y >= 49 && y <= 55) ? 92 : 90;
                    }
                    else
                    {
                        // Sharp tuck inward below cheekbone into maxilla
                        float u = (y - 57) / 7f;
                        xL = Mathf.RoundToInt(Mathf.Lerp(22f, 28f, u));
                        xR = Mathf.RoundToInt(Mathf.Lerp(90f, 81f, u));
                    }
                }

                // ---- Step 1: Paint left bone shell AND right recessed mech cranial shell ----
                for (int y = 4; y <= 64; y++)
                {
                    GetSkullRowBounds(y, out int xL, out int xR);
                    int splitX = GetSkullSplitX(y);
                    // Step-in mech silhouette by 2px at top/forehead (yTop=5..33) so bone overhang pops!
                    int mechXR = (y <= 33) ? xR - 2 : xR;

                    for (int x = xL; x <= mechXR; x++)
                    {
                        if (x <= splitX)
                        {
                            // ---- LEFT / LOWER: SOLID WARM IVORY BONE ----
                            if (x <= xL + 1 || y <= 5)
                            {
                                SetPx(t, x, y, outline);
                                continue;
                            }

                            Color col = bMain;
                            int distLeft = x - xL;
                            int distCrack = splitX - x;

                            // Smooth radial spherical bone shading lit from upper-left (28, 17) — zero flat horizontal bands!
                            float lx = x - 28f;
                            float ly = y - 17f;
                            float lightDist = Mathf.Sqrt(lx * lx * 0.72f + ly * ly * 0.95f);
                            if (distLeft <= 4 || (y >= 60 && distLeft <= 9))
                                col = bDark;
                            else if (distLeft <= 9 || (y >= 54 && distLeft <= 13))
                                col = bMid;
                            else if (lightDist <= 13f)
                                col = bHi;
                            else if (lightDist <= 27f)
                                col = bBr;
                            else if (distLeft <= 12)
                                col = bMid;
                            else
                                col = bMain;

                            // 3D fractured bone bevel thickness hugging the diagonal crack!
                            if (distCrack == 0)
                                col = outline;
                            else if (distCrack <= 2)
                                col = bHi;
                            else if (distCrack == 3)
                                col = bBr;

                            // Subtle underside jaw-tuck shadow
                            if (y >= 60 && distLeft <= 9)
                                col = bDark;

                            SetPx(t, x, y, col);
                        }
                        else
                        {
                            // ---- RIGHT / UPPER: RECESSED EXPOSED MECH CHASSIS ----
                            int distCrackR = x - splitX;
                            int distRight = mechXR - x;

                            // Continuous radial outer titanium dome rim wrapping cleanly from (36, 6) over the crown to (88, 30)!
                            float ex = (x - 51f) / 37f;
                            float ey = (27f - y) / 23.6f;
                            float mechR = (y <= 27) ? Mathf.Sqrt(ex * ex + ey * ey * 0.96f) : 0f;
                            bool onOuterOutline = (distRight <= 1) || (y <= 5) || (y <= 27 && mechR >= 0.955f);
                            bool onRimHi        = (distRight == 2) || (y <= 27 && mechR >= 0.910f);
                            bool onRimLight     = (distRight == 3) || (y <= 27 && mechR >= 0.865f);
                            bool onRimMid       = (distRight == 4) || (y <= 27 && mechR >= 0.820f);

                            if (onOuterOutline)
                            {
                                SetPx(t, x, y, outline);
                            }
                            else if (onRimHi)
                            {
                                SetPx(t, x, y, sHi);
                            }
                            else if (onRimLight)
                            {
                                Color rim = sLight;
                                if ((x + y) % 11 == 0 && y <= 24) rim = sDeep;
                                SetPx(t, x, y, rim);
                            }
                            else if (onRimMid)
                            {
                                SetPx(t, x, y, sMid);
                            }
                            else if (distCrackR <= 2)
                            {
                                // Deep drop shadow cast by thicker bone shell onto recessed mech interior!
                                SetPx(t, x, y, distCrackR == 1 ? socketBlack : outline);
                            }
                            else
                            {
                                // Dark armored inner cranial cavity
                                Color inner = sDeep;
                                if (((x + y * 2) % 9 == 0) && y < 32)
                                    inner = sDark;
                                SetPx(t, x, y, inner);
                            }
                        }
                    }
                }

                // Segmented brass rivets along the ENTIRE upper-right titanium dome rim (crown -> temple -> cheek)
                int[] rimRivetX = { 43, 52, 61, 70, 78 };
                for (int i = 0; i < rimRivetX.Length; i++)
                {
                    int rx = rimRivetX[i];
                    float ex = (rx - 51f) / 37f;
                    float ey = Mathf.Sqrt(Mathf.Max(0f, (1f - ex * ex) / 0.96f)) * 0.90f;
                    int ry = Mathf.RoundToInt(27f - ey * 23.6f);
                    SetPx(t, rx, ry, brBr);
                }

                // Segmented rivets along outer right titanium cranial frame
                int[] rimRivetY = { 10, 16, 22, 28, 35, 50, 56 };
                for (int i = 0; i < rimRivetY.Length; i++)
                {
                    int ry = rimRivetY[i];
                    GetSkullRowBounds(ry, out _, out int rx);
                    if (ry <= 33) rx -= 2;
                    SetPx(t, rx - 3, ry, brMd);
                }

                // Hairline fracture cracks branching leftward off the diagonal bone split
                if (!isDead)
                {
                    DrawThickLine(t, 44, 15, 34, 12, 1, bDark);
                    SetPx(t, 33, 12, bMid);
                    SetPx(t, 37, 13, bMid);
                    DrawThickLine(t, 50, 25, 42, 22, 1, bDark);
                    DrawThickLine(t, 61, 56, 54, 60, 1, bDark);
                    SetPx(t, 53, 60, bMid);
                }
                else
                {
                    DrawThickLine(t, 45, 16, 28, 11, 1, socketBlack);
                    DrawThickLine(t, 50, 26, 38, 22, 1, socketBlack);
                    DrawThickLine(t, 61, 56, 46, 62, 1, socketBlack);
                }

                // Jagged bone splinters poking slightly across the fracture lip for tactile 3D crack!
                int[] shardY = { 12, 24, 38, 52, 62 };
                for (int i = 0; i < shardY.Length; i++)
                {
                    int sy = shardY[i];
                    int sx = GetSkullSplitX(sy);
                    SetPx(t, sx + 1, sy, bBr);
                    SetPx(t, sx + 1, sy + 1, outline);
                    SetPx(t, sx + 2, sy, outline);
                }

                // ---- Step 2: Exposed Mech Brain / Mainframe Core (x=46..84, yTop=10..31) ----
                // Diagonal internal steel structural brace
                DrawThickLine(t, 49, 29, 82, 16, 2, sDark);
                DrawThickLine(t, 49, 28, 82, 15, 1, sMid);

                // Two precision brass gears inside cranial cavity
                DrawBrassGear(t, 51, 23, 4.2f, 8, brBr, brMd, sDeep);
                DrawBrassGear(t, 78, 22, 3.5f, 7, brBr, brMd, sDeep);

                // High-voltage copper & crimson conduits snaking from brain core to optic eye & cheek
                DrawQuadCurve(t, 69, 24, 78, 29, 76, 36, 20, 2, isDead ? deadSteelMid : cop);
                DrawQuadCurve(t, 58, 25, 60, 34, 66, 38, 20, 1, isDead ? deadBoneDark : red);
                DrawQuadCurve(t, 75, 22, 83, 30, 82, 50, 28, 1, isDead ? deadSteelMid : cop);

                // Mainframe neural energy core box (x=56..72, yTop=13..25)
                FillRect(t, 55, 12, 18, 14, outline);
                FillRect(t, 56, 13, 16, 12, sDark);
                DrawRectOutline(t, 56, 13, 16, 12, sMid);
                FillRect(t, 57, 14, 14, 10, socketBlack);
                // 3 vertical glowing vacuum-tube filaments
                int[] tubeX = { 59, 63, 67 };
                for (int ti = 0; ti < tubeX.Length; ti++)
                {
                    int tx = tubeX[ti];
                    if (isDead)
                    {
                        FillRect(t, tx, 15, 2, 8, deadSteelDark);
                        SetPx(t, tx, 16, deadSteelMid);
                    }
                    else if (isPowerDown)
                    {
                        FillRect(t, tx, 15, 2, 8, ti == 1 ? amberBright : red);
                        FillRect(t, tx, 17, 2, 4, amberBright);
                    }
                    else
                    {
                        FillRect(t, tx, 15, 2, 8, redDark);
                        FillRect(t, tx, 16, 2, 6, red);
                        FillRect(t, tx, 17, 2, 4, amber);
                        FillRect(t, tx, 18, 1, 2, amberBright);
                    }
                }
                // Top brass frame clamps on brain core
                SetPx(t, 56, 13, brBr); SetPx(t, 71, 13, brBr);
                SetPx(t, 56, 24, brMd); SetPx(t, 71, 24, brMd);

                // Re-stamp right-bone crack border above brain cavity edges cleanly
                for (int y = 9; y <= 32; y++)
                {
                    int sx = GetSkullSplitX(y);
                    SetPx(t, sx, y, outline);
                    SetPx(t, sx - 1, y, bHi);
                    SetPx(t, sx - 2, y, bHi);
                }

                // ---- Step 3: Upper Maxilla + 6 Teeth (left 4 ivory bone, right 2 cold steel fangs!) ----
                FillRect(t, 27, 64, 55, 20, outline);
                // Gum ridge bone (left) and riveted dark steel jaw plate (right)
                for (int y = 64; y <= 67; y++)
                {
                    int sx = GetSkullSplitX(y);
                    for (int x = 28; x <= 80; x++)
                    {
                        if (x < sx)
                            SetPx(t, x, y, y == 64 ? bMain : (y == 65 ? bBr : bMid));
                        else if (x == sx)
                            SetPx(t, x, y, outline);
                        else
                            SetPx(t, x, y, y == 64 ? sLight : (y == 65 ? sMid : sDark));
                    }
                }
                // Rivets on right mechanical maxilla plate
                SetPx(t, 72, 65, brBr); SetPx(t, 78, 65, brBr);
                // Deep dark oral gap behind teeth
                FillRect(t, 28, 67, 53, 16, isDead ? socketBlack : Color.Lerp(socketBlack, redDark, 0.25f));

                int[] toothX = { 29, 39, 49, 58, 67, 75 };
                int[] toothW = {  8,  8,  7,  7,  6,  6 };
                for (int ti = 0; ti < toothX.Length; ti++)
                {
                    int tx = toothX[ti];
                    int tw = toothW[ti];
                    bool isMechTooth = ti >= 4;
                    bool isCanine = (ti == 0 || ti == 5);
                    int th = isCanine ? 17 : 15; // Longer fierce canines!

                    if (!isMechTooth)
                    {
                        FillRect(t, tx, 67, tw, th, bMain);
                        FillRect(t, tx, 67, 1, th, bMid);
                        FillRect(t, tx + tw - 1, 67, 1, th, bMid);
                        FillRect(t, tx + 1, 68, tw - 2, th - 3, bBr);
                        FillRect(t, tx + 2, 68, Mathf.Max(1, tw - 4), 4, bHi);
                        // Rounded root or sharp canine tip
                        if (isCanine)
                        {
                            FillRect(t, tx, 67 + th - 3, 2, 3, socketBlack);
                            FillRect(t, tx + tw - 2, 67 + th - 3, 2, 3, socketBlack);
                            SetPx(t, tx + 2, 67 + th - 1, bBr);
                            SetPx(t, tx + 3, 67 + th - 1, bHi);
                        }
                        else
                        {
                            SetPx(t, tx, 67 + th - 1, socketBlack);
                            SetPx(t, tx + tw - 1, 67 + th - 1, socketBlack);
                        }
                    }
                    else
                    {
                        // Metallic steel/brass pointed fangs!
                        FillRect(t, tx, 67, tw, th - 2, sMid);
                        FillRect(t, tx + 1, 67, tw - 2, th - 3, sLight);
                        FillRect(t, tx + 1, 68, 2, th - 5, sHi);
                        FillRect(t, tx, 67, tw, 2, brMd);
                        SetPx(t, tx + 1, 67, brBr);
                        // Sharp tapered steel fang tip
                        int tipY = 67 + th - 2;
                        FillRect(t, tx + 1, tipY, tw - 2, 1, sHi);
                        FillRect(t, tx + 2, tipY + 1, Mathf.Max(1, tw - 4), 1, sLight);
                        SetPx(t, tx, tipY, socketBlack);
                        SetPx(t, tx + tw - 1, tipY, socketBlack);
                        SetPx(t, tx, tipY + 1, socketBlack);
                        SetPx(t, tx + tw - 1, tipY + 1, socketBlack);
                    }

                    // Bold 2px black tooth separation gap
                    if (ti < toothX.Length - 1)
                        FillRect(t, tx + tw, 67, 2, 16, socketBlack);
                }

                // ---- Step 4: Left Hollow Bone Eye Socket (x=22..47, yTop=31..50, center 36,41) ----
                for (int y = 31; y <= 50; y++)
                {
                    for (int x = 22; x <= 47; x++)
                    {
                        bool corner =
                            (x == 22 && (y <= 33 || y >= 48)) ||
                            (x == 47 && (y <= 33 || y >= 48)) ||
                            (x == 23 && (y == 31 || y == 50)) ||
                            (x == 46 && (y == 31 || y == 50));
                        if (corner) continue;
                        bool edge = (x == 22 || x == 47 || y == 31 || y == 50);
                        SetPx(t, x, y, edge ? bDeep : socketBlack);
                    }
                }
                // Menacing angry downward-sloping bone brow ridge overhanging inner-right corner!
                for (int x = 31; x <= 48; x++)
                {
                    int drop = Mathf.Clamp((x - 31) / 3, 0, 5);
                    FillRect(t, x, 30, 1, drop + 2, bBr);
                    SetPx(t, x, 30, bHi);
                    SetPx(t, x, 31 + drop, outline);
                }
                // Bright lower orbital bone rim highlight
                FillRect(t, 25, 51, 20, 1, bHi);
                FillRect(t, 26, 52, 18, 1, bBr);

                // Fierce crimson + amber glowing eye pupil inside left socket (center 36, 41)
                if (isPowerDown)
                {
                    DrawDisc(t, 36, 41, 4.2f, red);
                    FillRect(t, 35, 40, 3, 3, amberBright);
                    SetPx(t, 31, 41, amberBright);
                    SetPx(t, 41, 39, amberBright);
                }
                else if (!isDead)
                {
                    DrawDisc(t, 36, 41, 4.8f, redDark);
                    DrawDisc(t, 36, 41, 3.2f, red);
                    FillRect(t, 35, 40, 3, 3, amber);
                    FillRect(t, 36, 40, 2, 2, amberBright);
                }

                // ---- Step 5: Right Mechanical Optic Target Eye (center 73, 41) ----
                // Heavy chamfered steel lens turret housing (radius ~10px)
                DrawDisc(t, 73, 41, 10.6f, outline);
                DrawDisc(t, 73, 41, 9.6f, sDark);
                DrawDiscOutlineOnly(t, 73, 41, 9.6f, 7.6f, sMid);
                DrawDiscOutlineOnly(t, 73, 41, 9.6f, 8.6f, sLight);
                // Inner brass aperture ring
                DrawDiscOutlineOnly(t, 73, 41, 7.6f, 6.5f, brMd);
                // 4 mounting rivets around turret housing
                SetPx(t, 66, 35, brBr); SetPx(t, 80, 35, brBr);
                SetPx(t, 66, 47, brMd); SetPx(t, 80, 47, brMd);
                // Deep dark optical lens glass
                DrawDisc(t, 73, 41, 6.4f, socketBlack);

                if (isDead)
                {
                    // Extinguished cracked dark lens
                    DrawDisc(t, 73, 41, 5.5f, sDeep);
                    DrawThickLine(t, 69, 37, 77, 45, 1, deadSteelLight);
                    DrawThickLine(t, 76, 37, 70, 44, 1, deadSteelMid);
                }
                else if (isPowerDown)
                {
                    DrawDisc(t, 73, 41, 5.0f, redDark);
                    DrawDiscOutlineOnly(t, 73, 41, 4.4f, 3.2f, amber);
                    FillRect(t, 72, 40, 2, 2, amberBright);
                    DrawThickLine(t, 68, 38, 79, 44, 1, amberBright);
                }
                else
                {
                    // Sharp crimson outer ring + amber focus ring + 2x2 amberBright bullseye!
                    DrawDiscOutlineOnly(t, 73, 41, 5.8f, 4.1f, red);
                    DrawDiscOutlineOnly(t, 73, 41, 3.4f, 2.2f, amber);
                    // Crosshair ticks
                    SetPx(t, 73, 36, red); SetPx(t, 73, 46, red);
                    SetPx(t, 68, 41, red); SetPx(t, 78, 41, red);
                    FillRect(t, 72, 40, 2, 2, amberBright);
                }

                // Cold-steel angry downward-sloping brow armor plate (yTop=30..35) matching left bone brow!
                for (int x = 60; x <= 84; x++)
                {
                    int topSlant = Mathf.Max(0, (66 - x) / 3);
                    int drop = Mathf.Clamp((84 - x) / 4, 0, 6);
                    int yStart = 30 + topSlant / 2;
                    int hPlate = Mathf.Max(2, drop + 2 - topSlant / 2);
                    FillRect(t, x, yStart, 1, hPlate, sMid);
                    SetPx(t, x, yStart, sHi);
                    SetPx(t, x, yStart + hPlate - 1, outline);
                }
                SetPx(t, 82, 31, brBr);

                // ---- Step 6: Deep Inverted-Heart Nasal Cavity (x=49..60, yTop=51..63) ----
                for (int ny = 0; ny < 13; ny++)
                {
                    int nw = ny switch
                    {
                        0 => 2,
                        1 => 4,
                        2 => 6,
                        3 => 8,
                        4 => 10,
                        5 => 10,
                        6 => 11,
                        7 => 12,
                        8 => 12,
                        9 => 11,
                        10 => 10,
                        11 => 8,
                        _ => 4
                    };
                    int nx = 55 - nw / 2;
                    FillRect(t, nx, 51 + ny, nw, 1, socketBlack);
                }
                // Crisp bone nasal septum + bright left rim edge
                FillRect(t, 54, 53, 1, 10, bMid);
                FillRect(t, 55, 53, 1, 9, bDark);
                // Re-stamp right rim where split line touches nasal cavity
                FillRect(t, 49, 53, 1, 8, bBr);

                // ---- Step 7: Right Cheek Exposed Hydraulic Piston & Louvers (x=65..90, yTop=50..66) ----
                // Dark cooling louvers on cheek cavity
                for (int ly = 51; ly <= 59; ly += 3)
                {
                    FillRect(t, 66, ly, 10, 2, outline);
                    FillRect(t, 67, ly, 8, 1, sDark);
                }
                // Tiny crimson status indicator LED
                FillRect(t, 67, 61, 2, 2, isDead ? sDeep : (isPowerDown ? amberBright : red));

                // Diagonal brushed steel + brass hydraulic actuator from cheekbone down to maxilla
                DrawThickLine(t, 87, 50, 77, 64, 5, outline);
                DrawThickLine(t, 87, 50, 82, 57, 3, sDark);
                DrawThickLine(t, 86, 51, 82, 56, 1, brMd);
                FillRect(t, 83, 52, 3, 2, brBr);
                // Brushed bright piston rod sliding down to maxilla anchor
                DrawThickLine(t, 82, 57, 77, 64, 3, outline);
                DrawThickLine(t, 82, 57, 77, 64, 1, sHi);
                FillRect(t, 76, 63, 4, 3, sMid);
                SetPx(t, 77, 64, brBr);

                // ---- PowerDown electric arcs ----
                if (isPowerDown)
                {
                    DrawThickLine(t, 52, 16, 62, 24, 1, amberBright);
                    DrawThickLine(t, 66, 20, 78, 14, 1, amberBright);
                    DrawThickLine(t, 74, 48, 84, 56, 1, amberBright);
                    DrawThickLine(t, 55, 62, 66, 74, 1, amberBright);
                    FillRect(t, 71, 28, 3, 2, amberBright);
                    FillRect(t, 44, 42, 2, 2, red);
                }

                ApplyPixelOutline(t, outline);
                t.Apply();
            }

            for (int v = 0; v < 3; v++)
            {
                bool isPD = (v == 1);
                bool isDead = (v == 2);
                string fname = v == 0 ? "Sprite_BossSkullUpper" : (v == 1 ? "Sprite_BossSkullPowerDown" : "Sprite_BossSkullDead");
                Texture2D sk = CreateBlank(104, 100, Color.clear);
                BuildSkullUpperTexture(sk, isPD, isDead);
                SavePngAndConfigure(sk, $"{SpritesDir}/{fname}.png", true, 16f, new Vector2(0.5f, 0.22f));
            }

            // Map Editor thumbnail alias Sprite_BossBody0.png (PPU 26 so it stays ~4x4 tiles in editor!)
            {
                Texture2D thumb = CreateBlank(104, 100, Color.clear);
                BuildSkullUpperTexture(thumb, false, false);
                SavePngAndConfigure(thumb, $"{SpritesDir}/Sprite_BossBody0.png", true, 26f, new Vector2(0.5f, 0.5f));
            }

            // ------------------------------------------------------------
            // 3. GIANT HINGED LOWER JAW (80x38, 16 PPU, pivot 0.225, 0.7631579 -> px=18, yTop=9)
            //    1:1 aligned with upper skull teeth (jx = sx - 12, jy = sy - 67)
            // ------------------------------------------------------------
            for (int v = 0; v < 2; v++)
            {
                bool isDead = (v == 1);
                string fname = isDead ? "Sprite_BossSkullJawDead" : "Sprite_BossSkullJaw";
                Texture2D j = CreateBlank(80, 38, Color.clear);

                Color bHi    = isDead ? deadBoneHi : boneHighlight;
                Color bBr    = isDead ? deadBoneHi : boneBright;
                Color bMain  = isDead ? deadBoneMain : boneMain;
                Color bMid   = isDead ? deadBoneDark : boneMid;
                Color bDark  = isDead ? boneDeep : boneDark;
                Color sHi    = isDead ? deadSteelLight : steelHighlight;
                Color sLight = isDead ? deadSteelLight : steelLight;
                Color sMid   = isDead ? deadSteelMid : steelMid;
                Color sDark  = isDead ? deadSteelDark : steelDark;
                Color brBr   = isDead ? deadBoneMain : brassBright;
                Color brMd   = isDead ? deadBoneDark : brassMid;

                // Rear vertical jaw ramus (jx=12..21, jy=3..25) with brass hydraulic hinge bolt
                FillRect(j, 11, 2, 11, 24, outline);
                FillRect(j, 13, 4, 7, 20, bDark);
                FillRect(j, 14, 5, 5, 18, bMid);
                FillRect(j, 15, 5, 2, 16, bMain);
                // Brass hinge pivot bolt at (18, 9)
                DrawDisc(j, 18, 9, 3.2f, outline);
                DrawDisc(j, 18, 9, 2.2f, brMd);
                SetPx(j, 17, 8, brBr);

                // Dark oral floor behind lower teeth (jx=16..69, jy=12..24)
                FillRect(j, 15, 11, 56, 14, outline);
                FillRect(j, 16, 12, 54, 12, socketBlack);

                // 6 aligned teeth matching upper skull 1:1 (jx = sx - 12)
                int[] lToothX = { 17, 27, 37, 46, 55, 63 };
                int[] lToothW = {  8,  8,  7,  7,  6,  6 };
                for (int ti = 0; ti < lToothX.Length; ti++)
                {
                    int tx = lToothX[ti];
                    int tw = lToothW[ti];
                    bool isMech = ti >= 4;
                    if (!isMech)
                    {
                        FillRect(j, tx, 12, tw, 12, bMain);
                        FillRect(j, tx, 12, 1, 12, bMid);
                        FillRect(j, tx + tw - 1, 12, 1, 12, bMid);
                        FillRect(j, tx + 1, 13, tw - 2, 10, bBr);
                        FillRect(j, tx + 2, 13, Mathf.Max(1, tw - 4), 4, bHi);
                        SetPx(j, tx, 12, socketBlack);
                        SetPx(j, tx + tw - 1, 12, socketBlack);
                    }
                    else
                    {
                        // Cold steel / brass mechanical lower fangs!
                        FillRect(j, tx, 13, tw, 11, sMid);
                        FillRect(j, tx + 1, 13, tw - 2, 10, sLight);
                        FillRect(j, tx + 1, 14, 2, 8, sHi);
                        FillRect(j, tx, 22, tw, 2, brMd);
                        SetPx(j, tx + 1, 22, brBr);
                        // Sharp pointed fang top
                        FillRect(j, tx + 1, 12, tw - 2, 1, sHi);
                        SetPx(j, tx, 12, socketBlack);
                        SetPx(j, tx + tw - 1, 12, socketBlack);
                        SetPx(j, tx, 13, socketBlack);
                        SetPx(j, tx + tw - 1, 13, socketBlack);
                    }
                    if (ti < lToothX.Length - 1)
                        FillRect(j, tx + tw, 12, 2, 12, socketBlack);
                }

                // Heavy sculpted ivory bone chin bar (jx=15..70, jy=24..34)
                FillRect(j, 14, 23, 57, 12, outline);
                FillRect(j, 15, 24, 55, 10, bMain);
                FillRect(j, 16, 24, 53, 3, bBr);
                FillRect(j, 17, 24, 34, 1, bHi);
                FillRect(j, 16, 32, 53, 2, bDark);
                // Rear chin shadow
                FillRect(j, 15, 26, 9, 6, bMid);
                FillRect(j, 15, 28, 5, 4, bDark);

                // Riveted dark steel + brass reinforcement guard on front-right chin (echoes diagonal split!)
                FillRect(j, 52, 24, 19, 10, outline);
                FillRect(j, 53, 25, 17, 8, sDark);
                FillRect(j, 54, 25, 15, 2, sMid);
                FillRect(j, 54, 25, 12, 1, sLight);
                SetPx(j, 55, 27, brBr); SetPx(j, 67, 27, brBr);
                SetPx(j, 55, 31, brMd); SetPx(j, 67, 31, brMd);

                // Rounded chin corners
                SetPx(j, 70, 34, Color.clear); SetPx(j, 69, 34, outline); SetPx(j, 70, 33, outline);
                SetPx(j, 14, 34, Color.clear); SetPx(j, 15, 34, outline); SetPx(j, 14, 33, outline);

                ApplyPixelOutline(j, outline);
                j.Apply();
                SavePngAndConfigure(j, $"{SpritesDir}/{fname}.png", true, 16f, new Vector2(0.225f, 0.7631579f));
            }

            // ------------------------------------------------------------
            // 4. HEAVY BONE-STEEL HYDRAULIC ARM 3-PIECE KIT (native 16 PPU, facing RIGHT +X)
            // ------------------------------------------------------------
            // 4a. Upper Arm Humerus (68x24, pivot 10/68, 0.5 -> shoulder px=10, elbow px=58, span=48px=3.00u)
            {
                Texture2D u = CreateBlank(68, 24, Color.clear);
                // Parallel steel/brass hydraulic piston cylinder mounted below bone shaft
                FillRect(u, 15, 15, 38, 6, outline);
                FillRect(u, 16, 16, 22, 4, steelDark);
                FillRect(u, 17, 16, 20, 1, brassMid);
                FillRect(u, 38, 17, 14, 2, steelHighlight);
                FillRect(u, 37, 16, 3, 4, brassBright);

                // Heavy sculpted humerus bone shaft (yTop=6..15)
                FillRect(u, 10, 6, 48, 10, outline);
                FillRect(u, 11, 7, 46, 8, boneMain);
                FillRect(u, 12, 7, 44, 2, boneBright);
                FillRect(u, 14, 7, 38, 1, boneHighlight);
                FillRect(u, 12, 13, 44, 2, boneMid);
                FillRect(u, 12, 14, 44, 1, boneDark);

                // Slight midshaft anatomical waist taper
                FillRect(u, 30, 6, 8, 1, Color.clear);
                FillRect(u, 30, 15, 8, 1, Color.clear);
                FillRect(u, 30, 7, 8, 1, outline);
                FillRect(u, 30, 14, 8, 1, outline);
                // Steel clamp collar around midshaft
                FillRect(u, 27, 6, 4, 10, outline);
                FillRect(u, 28, 7, 2, 8, steelMid);
                SetPx(u, 28, 8, brassBright);

                // Heavy bulbous shoulder condyle (px=10, y=12)
                DrawDisc(u, 10, 12, 8.6f, outline);
                DrawDisc(u, 10, 12, 7.2f, boneMain);
                DrawDisc(u, 8, 9, 4.0f, boneBright);
                DrawDiscOutlineOnly(u, 10, 12, 5.2f, 3.6f, steelDark);
                DrawDisc(u, 10, 12, 2.4f, redDark);
                SetPx(u, 9, 11, brassBright);

                // Heavy elbow condyle (px=58, y=12)
                DrawDisc(u, 58, 12, 7.4f, outline);
                DrawDisc(u, 58, 12, 6.0f, boneMain);
                DrawDisc(u, 56, 9, 3.2f, boneBright);
                DrawDiscOutlineOnly(u, 58, 12, 4.2f, 2.8f, steelMid);
                SetPx(u, 58, 12, brassMid);

                ApplyPixelOutline(u, outline);
                u.Apply();
                SavePngAndConfigure(u, $"{SpritesDir}/Sprite_BossArmUpper.png", true, 16f, new Vector2(10f / 68f, 0.5f));
            }

            // 4b. Forearm Twin Radius + Ulna + Hydraulic Cylinder (74x24, pivot 10/74, 0.5 -> elbow px=10, wrist px=64, span=54px=3.375u)
            {
                Texture2D f = CreateBlank(74, 24, Color.clear);
                // Upper Radius bone shaft
                FillRect(f, 11, 3, 52, 7, outline);
                FillRect(f, 12, 4, 50, 5, boneMain);
                FillRect(f, 13, 4, 48, 2, boneBright);
                FillRect(f, 15, 4, 44, 1, boneHighlight);
                FillRect(f, 13, 8, 48, 1, boneMid);
                // Lower Ulna bone shaft
                FillRect(f, 11, 14, 52, 7, outline);
                FillRect(f, 12, 15, 50, 5, boneMid);
                FillRect(f, 13, 15, 48, 2, boneMain);
                FillRect(f, 13, 19, 48, 1, boneDark);

                // Central hollow skeletal gap with internal slim hydraulic rod
                FillRect(f, 17, 10, 40, 4, socketBlack);
                FillRect(f, 18, 11, 20, 2, steelDark);
                FillRect(f, 38, 11, 18, 2, steelLight);
                FillRect(f, 38, 11, 18, 1, steelHighlight);
                // Twin brass/steel clamping bands binding radius + ulna
                int[] bandX = { 25, 46 };
                for (int bi = 0; bi < bandX.Length; bi++)
                {
                    int bx = bandX[bi];
                    FillRect(f, bx, 2, 5, 20, outline);
                    FillRect(f, bx + 1, 3, 3, 18, steelMid);
                    FillRect(f, bx + 1, 4, 1, 16, steelLight);
                    SetPx(f, bx + 2, 5, brassBright);
                    SetPx(f, bx + 2, 18, brassMid);
                }

                // Heavy elbow condyle (px=10, y=12)
                DrawDisc(f, 10, 12, 7.6f, outline);
                DrawDisc(f, 10, 12, 6.2f, boneMain);
                DrawDisc(f, 8, 9, 3.3f, boneBright);
                DrawDisc(f, 10, 12, 2.5f, redDark);
                SetPx(f, 9, 11, brassBright);

                // Heavy wrist carpal condyle (px=64, y=12)
                DrawDisc(f, 64, 12, 6.6f, outline);
                DrawDisc(f, 64, 12, 5.2f, boneMain);
                DrawDisc(f, 62, 9, 2.8f, boneBright);
                DrawDiscOutlineOnly(f, 64, 12, 4.0f, 2.6f, steelMid);
                SetPx(f, 64, 12, brassMid);

                ApplyPixelOutline(f, outline);
                f.Apply();
                SavePngAndConfigure(f, $"{SpritesDir}/Sprite_BossArmFore.png", true, 16f, new Vector2(10f / 74f, 0.5f));
            }

            // 4c. Giant 4-Clawed Bone-Steel Hand (68x44, pivot wrist 11/68, 1 - 14/44 -> px=11, yTop=14)
            //     Claw tips plant cleanly onto ground at yTop=34..37 (~1.31u below wrist)
            {
                Texture2D h = CreateBlank(68, 44, Color.clear);
                int[][] fingerPts =
                {
                    new[] { 18, 19, 14, 28, 18, 36 }, // Heavy opposable rear thumb claw
                    new[] { 29, 18, 32, 27, 30, 36 }, // Rear gripping claw
                    new[] { 41, 15, 48, 25, 46, 37 }, // Heavy middle bone-steel talon
                    new[] { 46, 11, 58, 18, 63, 34 }  // Huge reaching front talon
                };

                // Pass 1: Unified dark silhouette outline across wrist, armored palm, knuckles & 4 giant fingers
                DrawDisc(h, 11, 14, 7.6f, outline);
                DrawThickLine(h, 12, 14, 41, 12, 12, outline);
                FillRect(h, 31, 6, 19, 13, outline);
                for (int fi = 0; fi < fingerPts.Length; fi++)
                {
                    int[] p = fingerPts[fi];
                    DrawThickLine(h, p[0], p[1], p[2], p[3], 7, outline);
                    DrawDisc(h, p[2], p[3], 3.4f, outline);
                    DrawThickLine(h, p[2], p[3], p[4], p[5], 5, outline);
                }

                // Pass 2: Seamless bone palm + rounded wrist joint cuff overlapping palm cleanly
                DrawThickLine(h, 14, 14, 40, 12, 9, boneMain);
                DrawThickLine(h, 15, 11, 41, 9, 3, boneBright);
                DrawThickLine(h, 18, 10, 38, 8, 1, boneHighlight);
                FillRect(h, 32, 7, 17, 11, boneMain);
                FillRect(h, 33, 7, 15, 4, boneBright);
                FillRect(h, 34, 7, 13, 1, boneHighlight);
                // Soften top knuckle corners for sculpted hand silhouette
                SetPx(h, 31, 6, Color.clear); SetPx(h, 49, 6, Color.clear);
                SetPx(h, 32, 7, outline); SetPx(h, 48, 7, outline);
                // Riveted dark steel wrist cuff overlapping palm root seamlessly
                DrawDisc(h, 11, 14, 6.2f, steelDark);
                DrawDiscOutlineOnly(h, 11, 14, 6.0f, 4.2f, steelMid);
                DrawDisc(h, 11, 14, 2.5f, brassMid);
                SetPx(h, 10, 13, brassBright);
                // Palm knuckle steel plate + rivets
                FillRect(h, 32, 12, 16, 4, steelMid);
                FillRect(h, 33, 12, 14, 1, steelLight);
                SetPx(h, 34, 14, brassBright);
                SetPx(h, 40, 14, brassBright);
                SetPx(h, 45, 14, brassBright);
                // Subtle metacarpal shading grooves
                FillRect(h, 24, 12, 1, 5, boneMid);
                FillRect(h, 29, 12, 1, 5, boneMid);

                // Pass 3: Articulated thick bone fingers + sharp cold-steel talons + crisp brass knuckle rivets on top!
                for (int fi = 0; fi < fingerPts.Length; fi++)
                {
                    int[] p = fingerPts[fi];
                    Color fMain = fi >= 2 ? boneBright : boneMain;
                    Color fHi = fi >= 2 ? boneHighlight : boneBright;
                    // Proximal bone phalanx
                    DrawThickLine(h, p[0], p[1], p[2], p[3], 4, fMain);
                    DrawThickLine(h, p[0], p[1] - 1, p[2], p[3] - 1, 1, fHi);
                    // Sharp cold-steel talon claw digging into floor
                    DrawThickLine(h, p[2], p[3], p[4], p[5], 3, steelLight);
                    DrawThickLine(h, p[2], p[3], p[4], p[5], 1, steelHighlight);
                    SetPx(h, p[4], p[5], boneHighlight);
                    // Brass-riveted steel knuckle cap drawn LAST so it stays razor crisp!
                    DrawDisc(h, p[2], p[3], 2.2f, steelDark);
                    DrawDisc(h, p[2], p[3], 1.4f, steelMid);
                    SetPx(h, p[2], p[3], brassBright);
                }

                ApplyPixelOutline(h, outline);
                h.Apply();
                SavePngAndConfigure(h, $"{SpritesDir}/Sprite_BossHand.png", true, 16f, new Vector2(11f / 68f, 1f - 14f / 44f));
            }

            // ============================================================
            // POWER BREAKER SWITCH CONSOLE (24x32, 1.5x2 tiles)
            // ============================================================
            Color metalShadow = HexCol("#111811");
            Color metalBase = HexCol("#1B241B");
            Color metalLight = HexCol("#2B3829");

            for (int state = 0; state < 2; state++)
            {
                bool poweredOff = (state == 1); // ON sprite = lever pulled down (boss power cut, green SAFE lamp!)
                Texture2D t = CreateBlank(24, 32, Color.clear);

                // Heavy floor base pedestal (y: 26..31)
                FillRect(t, 2, 26, 20, 6, metalShadow);
                FillRect(t, 3, 27, 18, 4, metalBase);
                FillRect(t, 3, 26, 18, 1, metalLight);
                // Bottom thick armored power cables
                FillRect(t, 4, 29, 4, 2, metalShadow);
                FillRect(t, 5, 29, 2, 1, poweredOff ? edgeDark : amber);
                FillRect(t, 16, 29, 4, 2, metalShadow);
                FillRect(t, 17, 29, 2, 1, poweredOff ? edgeDark : red);

                // Vertical console body (x: 5..18, y: 11..26)
                FillRect(t, 5, 11, 14, 15, metalShadow);
                FillRect(t, 6, 12, 12, 13, metalBase);
                DrawRectOutline(t, 5, 11, 14, 15, poweredOff ? main : amber);

                // Status beacon lamp on upper console face (x: 8..15, y: 13..17)
                FillRect(t, 8, 13, 8, 5, RetroPalette.ScreenBg);
                Color lampCore = poweredOff ? bright : red;
                Color lampGlow = poweredOff ? main : amberBright;
                FillRect(t, 9, 14, 6, 3, lampCore);
                FillRect(t, 10, 14, 4, 1, lampGlow);

                // Hazard warning stripes along lower housing (y: 21..23)
                for (int sx = 7; sx <= 16; sx++)
                {
                    bool s = ((sx / 2) % 2) == 0;
                    FillRect(t, sx, 21, 1, 3, s ? (poweredOff ? edgeDark : amber) : RetroPalette.ScreenBg);
                }

                // Heavy throw lever arm & handle
                if (!poweredOff)
                {
                    // Lever raised HIGH up (alert: pull to cut power!)
                    FillRect(t, 10, 4, 4, 8, metalLight);
                    FillRect(t, 11, 5, 2, 7, metalBase);
                    // Prominent red/amber T-handle at top (y: 1..5)
                    FillRect(t, 4, 1, 16, 5, metalShadow);
                    FillRect(t, 5, 2, 14, 3, red);
                    FillRect(t, 6, 2, 12, 1, amberBright);
                    FillRect(t, 6, 4, 12, 1, redDark);
                }
                else
                {
                    // Lever slammed DOWN and locked (boss power cut, bright green safety handle!)
                    FillRect(t, 10, 18, 4, 7, metalLight);
                    FillRect(t, 11, 19, 2, 5, metalBase);
                    FillRect(t, 4, 22, 16, 5, metalShadow);
                    FillRect(t, 5, 23, 14, 3, main);
                    FillRect(t, 6, 23, 12, 1, bright);
                    FillRect(t, 6, 25, 12, 1, edgeDark);
                }

                ApplyPixelOutline(t, RetroPalette.ScreenBg);
                t.Apply();
                SavePngAndConfigure(t, $"{SpritesDir}/{(poweredOff ? "Sprite_PowerBreakerOn" : "Sprite_PowerBreakerOff")}.png", true, 16f);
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
