using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Phosphor94.Editor
{
    public static class SceneSetupBuilder
    {
        private const int LayerGround = 8;
        private const int LayerHazard = 9;
        private const int LayerPlayer = 10;
        private const int LayerMonitorFrame = 11;

        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string NoFrictionMatPath = "Assets/Art/PlayerNoFriction.physicsMaterial2D";

        private struct SharedSceneRig
        {
            public Camera GameCam;
            public RetroCameraRig CameraRig;
            public Camera DispCam;
            public MonitorBezelController BezelCtrl;
            public RectTransform CrtScreenRect;
            public GameObject InScreenCanvasGo;
            public CrtGraphicRaycaster CrtRaycaster;
            public Font DosFont;
            public Sprite WhiteSq;
            public Material TiledMat;
        }

        [MenuItem("BotRush/Build All Scenes")]
        public static void BuildAllScenes()
        {
            ConfigureProjectSettings();
            RetroAssetGenerator.GenerateAllAssets();

            BuildMainMenuScene();
            BuildSampleScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(SampleScenePath, true)
            };

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Debug.Log("[BotRush] All scenes built and BuildSettings configured (MainMenu -> SampleScene).");
        }

        [MenuItem("Phosphor94/Build Full Live Scene")]
        public static void BuildFullScene()
        {
            BuildAllScenes();
        }

        private static SharedSceneRig BuildSharedRig(string keyHintNote, bool includeCameraRig, bool includeParallax)
        {
            Font dosFont = AssetDatabase.LoadAssetAtPath<Font>(RetroAssetGenerator.FontAssetPath);
            RenderTexture crtRt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RetroAssetGenerator.RenderTexPath);
            Material crtMat = AssetDatabase.LoadAssetAtPath<Material>(RetroAssetGenerator.CrtMatPath);
            Sprite bezelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RetroAssetGenerator.BezelPath);
            Sprite whiteSq = LoadSprite("Sprite_WhiteSquare");
            Sprite glowCircle = LoadSprite("Sprite_GlowCircle");
            Material tiledMat = AssetDatabase.LoadAssetAtPath<Material>(RetroAssetGenerator.TiledMatPath);

            // 1. CAMERAS
            GameObject gameCamGo = new GameObject("GameCamera");
            gameCamGo.tag = "MainCamera";
            gameCamGo.transform.position = new Vector3(12f, 7f, -10f);
            Camera gameCam = gameCamGo.AddComponent<Camera>();
            gameCam.orthographic = true;
            gameCam.orthographicSize = 6.75f; // Exact 24 x 13.5 tiles at 16 PPU on 768x432 (16:9)
            gameCam.nearClipPlane = 0.1f;
            gameCam.farClipPlane = 100f;
            gameCam.clearFlags = CameraClearFlags.SolidColor;
            gameCam.backgroundColor = RetroPalette.ScreenBg;
            gameCam.targetTexture = crtRt;
            gameCam.allowHDR = false;
            gameCam.allowMSAA = false;
            gameCam.depth = 0;
            gameCam.cullingMask = (1 << 0) | (1 << 5) | (1 << LayerGround) | (1 << LayerHazard) | (1 << LayerPlayer);
            var gameCamUrp = gameCamGo.AddComponent<UniversalAdditionalCameraData>();
            gameCamUrp.renderPostProcessing = false;
            gameCamUrp.antialiasing = AntialiasingMode.None;

            RetroCameraRig camRig = null;
            if (includeCameraRig)
            {
                camRig = gameCamGo.AddComponent<RetroCameraRig>();
                SetRef(camRig, "_cam", gameCam);
            }

            GameObject dispCamGo = new GameObject("MonitorDisplayCamera");
            dispCamGo.transform.position = new Vector3(0f, 0f, -10f);
            Camera dispCam = dispCamGo.AddComponent<Camera>();
            dispCam.orthographic = true;
            dispCam.orthographicSize = 5f;
            dispCam.nearClipPlane = 0.1f;
            dispCam.farClipPlane = 50f;
            dispCam.clearFlags = CameraClearFlags.SolidColor;
            dispCam.backgroundColor = RetroPalette.BezelMid;
            dispCam.targetDisplay = 0;
            dispCam.allowHDR = false;
            dispCam.allowMSAA = false;
            dispCam.depth = 10;
            dispCam.cullingMask = (1 << LayerMonitorFrame);
            var dispCamUrp = dispCamGo.AddComponent<UniversalAdditionalCameraData>();
            dispCamUrp.renderPostProcessing = false;
            dispCamUrp.antialiasing = AntialiasingMode.None;
            dispCamGo.AddComponent<AudioListener>();

            // 2. EVENT SYSTEM (New Input System ONLY)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 3. STANDALONE PERSISTENT AUDIO MANAGER ROOT
            GameObject audioGo = new GameObject("AudioManager");
            audioGo.AddComponent<RetroAudioManager>();

            // 4. MONITOR BEZEL CANVAS (Outer 1920x1080 CRT Chassis)
            GameObject bezelCanvasGo = new GameObject("MonitorBezelCanvas");
            Canvas bezelCanvas = bezelCanvasGo.AddComponent<Canvas>();
            bezelCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            bezelCanvas.worldCamera = dispCam;
            bezelCanvas.planeDistance = 5f;
            bezelCanvas.sortingOrder = 0;

            CanvasScaler bezelScaler = bezelCanvasGo.AddComponent<CanvasScaler>();
            bezelScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bezelScaler.referenceResolution = new Vector2(RetroAssetGenerator.BezelWidth, RetroAssetGenerator.BezelHeight);
            bezelScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            bezelScaler.matchWidthOrHeight = 0.5f;
            bezelCanvasGo.AddComponent<GraphicRaycaster>();

            // Live CRT Screen RawImage aligned pixel-for-pixel with cutout (+8px bleed under inner bezel rim)
            GameObject screenGo = CreateUiObject("CRTScreenImage", bezelCanvasGo.transform);
            RectTransform screenRt = screenGo.GetComponent<RectTransform>();
            screenRt.anchorMin = new Vector2(0.5f, 0.5f);
            screenRt.anchorMax = new Vector2(0.5f, 0.5f);
            screenRt.pivot = new Vector2(0.5f, 0.5f);
            screenRt.anchoredPosition = new Vector2(0f, RetroAssetGenerator.CutoutCenterOffsetY);
            screenRt.sizeDelta = new Vector2(RetroAssetGenerator.CutoutWidth + 16f, RetroAssetGenerator.CutoutHeight + 16f);
            RawImage screenRaw = screenGo.AddComponent<RawImage>();
            screenRaw.texture = crtRt;
            screenRaw.material = crtMat;
            screenRaw.color = Color.white;
            screenRaw.raycastTarget = false;

            // Full-screen sculpted 3D 90s beige CRT plastic frame covering 100% of display
            GameObject frameGo = CreateUiObject("CRTBezelImage", bezelCanvasGo.transform);
            StretchFull(frameGo.GetComponent<RectTransform>());
            Image frameImg = frameGo.AddComponent<Image>();
            frameImg.sprite = bezelSprite;
            frameImg.preserveAspect = false;
            frameImg.color = Color.white;
            frameImg.raycastTarget = false;

            // Chin badge text (bottom-left recessed metallic plate)
            Text badgeText = CreateText(
                "MonitorBadgeText",
                bezelCanvasGo.transform,
                dosFont,
                "BOT RUSH",
                16,
                RetroPalette.BezelLight,
                TextAnchor.MiddleCenter);
            RectTransform badgeRt = badgeText.rectTransform;
            badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(342f - 960f, 49f - 540f);
            badgeRt.sizeDelta = new Vector2(288f, 40f);

            // Chin taped sticky note text (bottom-center)
            Text noteText = CreateText(
                "MonitorKeyHintNote",
                bezelCanvasGo.transform,
                dosFont,
                keyHintNote,
                16,
                RetroPalette.NoteInk,
                TextAnchor.MiddleCenter);
            noteText.horizontalOverflow = HorizontalWrapMode.Overflow;
            noteText.verticalOverflow = VerticalWrapMode.Overflow;
            noteText.lineSpacing = 1.15f;
            RectTransform noteRt = noteText.rectTransform;
            noteRt.anchorMin = noteRt.anchorMax = new Vector2(0.5f, 0.5f);
            noteRt.anchoredPosition = new Vector2(960f - 960f, 49f - 540f);
            noteRt.sizeDelta = new Vector2(520f, 44f);

            // Circular Power LED glow + core
            GameObject ledGlowGo = CreateUiObject("PowerLEDGlow", bezelCanvasGo.transform);
            RectTransform ledGlowRt = ledGlowGo.GetComponent<RectTransform>();
            ledGlowRt.anchorMin = ledGlowRt.anchorMax = new Vector2(0.5f, 0.5f);
            ledGlowRt.anchoredPosition = new Vector2(1574f - 960f, 49f - 540f);
            ledGlowRt.sizeDelta = new Vector2(38f, 38f);
            Image ledGlowImg = ledGlowGo.AddComponent<Image>();
            ledGlowImg.sprite = glowCircle != null ? glowCircle : whiteSq;
            ledGlowImg.color = RetroPalette.WithAlpha(RetroPalette.PhosphorMain, 0.35f);
            ledGlowImg.raycastTarget = false;

            GameObject ledGo = CreateUiObject("PowerLED", bezelCanvasGo.transform);
            RectTransform ledRt = ledGo.GetComponent<RectTransform>();
            ledRt.anchorMin = ledRt.anchorMax = new Vector2(0.5f, 0.5f);
            ledRt.anchoredPosition = new Vector2(1574f - 960f, 49f - 540f);
            ledRt.sizeDelta = new Vector2(15f, 15f);
            Image ledImg = ledGo.AddComponent<Image>();
            ledImg.sprite = glowCircle != null ? glowCircle : whiteSq;
            ledImg.color = RetroPalette.PhosphorMain;
            ledImg.raycastTarget = false;

            // Physical 3D power / degauss switch button
            GameObject degaussGo = CreateUiObject("DegaussButton", bezelCanvasGo.transform);
            RectTransform degRt = degaussGo.GetComponent<RectTransform>();
            degRt.anchorMin = degRt.anchorMax = new Vector2(0.5f, 0.5f);
            degRt.anchoredPosition = new Vector2(1670f - 960f, 49f - 540f);
            degRt.sizeDelta = new Vector2(100f, 40f);
            Image degImg = degaussGo.AddComponent<Image>();
            degImg.sprite = whiteSq;
            degImg.color = new Color(0.18f, 0.16f, 0.13f, 0.10f);
            Button degaussBtn = degaussGo.AddComponent<Button>();
            Navigation degNav = degaussBtn.navigation;
            degNav.mode = Navigation.Mode.None;
            degaussBtn.navigation = degNav;
            Text degLabel = CreateText("Label", degaussGo.transform, dosFont, "DG", 16, RetroPalette.BezelRecess, TextAnchor.MiddleCenter);
            StretchFull(degLabel.rectTransform);

            SetLayerRecursive(bezelCanvasGo, LayerMonitorFrame);

            MonitorBezelController bezelCtrl = bezelCanvasGo.AddComponent<MonitorBezelController>();
            SetRef(bezelCtrl, "_crtScreenImage", screenRaw);
            SetRef(bezelCtrl, "_crtMaterial", crtMat);
            SetRef(bezelCtrl, "_powerLed", ledImg);
            SetRef(bezelCtrl, "_powerLedGlow", ledGlowImg);
            SetRef(bezelCtrl, "_degaussButton", degaussBtn);
            SetRef(bezelCtrl, "_keyHintNoteText", noteText);

            // 5. OPTIONAL PARALLAX BACKGROUND
            if (includeParallax)
            {
                GameObject parallaxGo = new GameObject("CodeParallaxBackground");
                CodeParallaxBackground parallax = parallaxGo.AddComponent<CodeParallaxBackground>();
                SetRef(parallax, "_gameCamera", gameCam);
                SetRef(parallax, "_gridTexture", AssetDatabase.LoadAssetAtPath<Texture2D>($"{RetroAssetGenerator.SpritesDir}/Bg_GridTile.png"));
                SetRef(parallax, "_codeTexture", AssetDatabase.LoadAssetAtPath<Texture2D>($"{RetroAssetGenerator.SpritesDir}/Bg_CodeColumn.png"));
                SetRef(parallax, "_tiledBaseMaterial", tiledMat);
            }

            // 6. IN-SCREEN TERMINAL CANVAS (768x432 rendered inside CRT with barrel-distorted raycaster)
            GameObject uiCanvasGo = new GameObject("InScreenCanvas");
            Canvas uiCanvas = uiCanvasGo.AddComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            uiCanvas.worldCamera = gameCam;
            uiCanvas.planeDistance = 2f;
            uiCanvas.sortingOrder = 50;

            CanvasScaler uiScaler = uiCanvasGo.AddComponent<CanvasScaler>();
            uiScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            uiScaler.referenceResolution = new Vector2(RetroAssetGenerator.RenderTexWidth, RetroAssetGenerator.RenderTexHeight);
            uiScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            uiScaler.matchWidthOrHeight = 0.5f;

            CrtGraphicRaycaster crtRaycaster = uiCanvasGo.AddComponent<CrtGraphicRaycaster>();
            SetRef(crtRaycaster, "_crtScreenRect", screenRt);
            SetRef(crtRaycaster, "_displayCamera", dispCam);
            SetRef(crtRaycaster, "_bezelController", bezelCtrl);

            return new SharedSceneRig
            {
                GameCam = gameCam,
                CameraRig = camRig,
                DispCam = dispCam,
                BezelCtrl = bezelCtrl,
                CrtScreenRect = screenRt,
                InScreenCanvasGo = uiCanvasGo,
                CrtRaycaster = crtRaycaster,
                DosFont = dosFont,
                WhiteSq = whiteSq,
                TiledMat = tiledMat
            };
        }

        private static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SharedSceneRig rig = BuildSharedRig(
                "A/D:MOVE  SPACE:JUMP S+SPC:DROP\nW/S+SHIFT/K:8-DASH  ESC:BACK",
                includeCameraRig: false,
                includeParallax: true);

            Font dosFont = rig.DosFont;
            Sprite whiteSq = rig.WhiteSq;
            Transform root = rig.InScreenCanvasGo.transform;

            Sprite mascotIdle0 = LoadSprite("Player_Idle0");
            Sprite mascotIdle1 = LoadSprite("Player_Idle1");
            Sprite playIcon = LoadSprite("Sprite_PlayIcon");
            Sprite checkIcon = LoadSprite("Sprite_CheckIcon");
            Sprite lockIcon = LoadSprite("Sprite_LockIcon");
            Sprite starFilledIcon = LoadSprite("Sprite_StarIcon");
            Sprite starEmptyIcon = LoadSprite("Sprite_StarEmptyIcon");

            // --- MAIN MENU PANEL ---
            GameObject mainMenuPanel = CreateUiObject("MainMenuPanel", root);
            StretchFull(mainMenuPanel.GetComponent<RectTransform>());

            // Full-width dark terminal guard band behind title & mascot
            GameObject titleBand = CreateUiObject("TitleGuardBand", mainMenuPanel.transform);
            RectTransform tbRt = titleBand.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 0.5f);
            tbRt.anchorMax = new Vector2(1f, 0.5f);
            tbRt.pivot = new Vector2(0.5f, 0.5f);
            tbRt.anchoredPosition = new Vector2(0f, 92f);
            tbRt.sizeDelta = new Vector2(0f, 118f);
            Image tbImg = titleBand.AddComponent<Image>();
            tbImg.sprite = whiteSq;
            tbImg.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0.82f);
            tbImg.raycastTarget = false;

            AddHorizontalRule(titleBand.transform, "BandTopLine", 1f, RetroPalette.PhosphorDark, whiteSq);
            AddHorizontalRule(titleBand.transform, "BandBottomLine", 0f, RetroPalette.PhosphorDark, whiteSq);

            // Animated little CRT robot mascot left of title
            GameObject mascotGo = CreateUiObject("MascotImage", mainMenuPanel.transform);
            RectTransform mascotRt = mascotGo.GetComponent<RectTransform>();
            mascotRt.anchorMin = mascotRt.anchorMax = new Vector2(0.5f, 0.5f);
            mascotRt.anchoredPosition = new Vector2(-184f, 108f);
            mascotRt.sizeDelta = new Vector2(48f, 48f);
            Image mascotImg = mascotGo.AddComponent<Image>();
            mascotImg.sprite = mascotIdle0;
            mascotImg.preserveAspect = true;
            mascotImg.raycastTarget = false;

            Text titleShadow = CreateText("TitleShadow", mainMenuPanel.transform, dosFont, "BOT RUSH", 32, RetroPalette.PhosphorDark, TextAnchor.MiddleCenter);
            titleShadow.rectTransform.anchorMin = titleShadow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            titleShadow.rectTransform.anchoredPosition = new Vector2(4f, 106f);
            titleShadow.rectTransform.sizeDelta = new Vector2(360f, 52f);

            Text titleMain = CreateText("TitleMain", mainMenuPanel.transform, dosFont, "BOT RUSH", 32, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            titleMain.rectTransform.anchorMin = titleMain.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            titleMain.rectTransform.anchoredPosition = new Vector2(0f, 110f);
            titleMain.rectTransform.sizeDelta = new Vector2(360f, 52f);

            Text subtitle = CreateText("Subtitle", mainMenuPanel.transform, dosFont, "90S CRT TERMINAL RUNNER", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            subtitle.rectTransform.anchorMin = subtitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, 56f);
            subtitle.rectTransform.sizeDelta = new Vector2(520f, 26f);

            // 4 Core Buttons
            Button startBtn = CreateBorderedMenuButton("StartButton", mainMenuPanel.transform, dosFont, whiteSq, "START GAME", new Vector2(0f, 2f), 300f, 36f, RetroPalette.PhosphorMain, RetroPalette.PhosphorBright);
            Button editorBtn = CreateBorderedMenuButton("EditorButton", mainMenuPanel.transform, dosFont, whiteSq, "MAP EDITOR", new Vector2(0f, -40f), 300f, 36f, RetroPalette.AmberAccent, RetroPalette.AmberBright);
            Button settingsBtn = CreateBorderedMenuButton("SettingsButton", mainMenuPanel.transform, dosFont, whiteSq, "SETTINGS", new Vector2(0f, -82f), 300f, 36f, RetroPalette.PhosphorDark, RetroPalette.PhosphorBright);
            Button quitBtn = CreateBorderedMenuButton("QuitButton", mainMenuPanel.transform, dosFont, whiteSq, "QUIT GAME", new Vector2(0f, -124f), 300f, 36f, RetroPalette.PhosphorDark, RetroPalette.AmberAccent);

            // Bottom progress footer
            Text progressFooter = CreateText("ProgressFooterText", mainMenuPanel.transform, dosFont, "CLR:0/8  *0/24  BEST:--:--.--", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            progressFooter.rectTransform.anchorMin = progressFooter.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            progressFooter.rectTransform.anchoredPosition = new Vector2(0f, -172f);
            progressFooter.rectTransform.sizeDelta = new Vector2(640f, 28f);

            // --- LEVEL SELECT PANEL ---
            GameObject levelPanel = CreateUiObject("LevelSelectPanel", root);
            StretchFull(levelPanel.GetComponent<RectTransform>());
            Image levelMask = levelPanel.AddComponent<Image>();
            levelMask.sprite = whiteSq;
            levelMask.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0.78f);

            GameObject levelBox = CreateBorderedBox("LevelSelectWindow", levelPanel.transform, whiteSq, 640f, 344f);

            Text levelHeader = CreateText("LevelSelectHeaderText", levelBox.transform, dosFont, "SELECT SECTOR [1/8] P1/2", 16, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
            levelHeader.rectTransform.anchorMin = levelHeader.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            levelHeader.rectTransform.anchoredPosition = new Vector2(0f, 132f);
            levelHeader.rectTransform.sizeDelta = new Vector2(580f, 28f);

            const int rowsPerPage = 4;
            MainMenuController.LevelRowWidgets[] rows = new MainMenuController.LevelRowWidgets[rowsPerPage];
            float[] rowYs = { 92f, 44f, -4f, -52f };
            for (int i = 0; i < rowsPerPage; i++)
            {
                rows[i] = CreateLevelRow($"LevelRow_{i + 1}", levelBox.transform, dosFont, whiteSq, i, rowYs[i], 42f, playIcon, lockIcon, starEmptyIcon);
            }

            Text levelFeedback = CreateText("LevelFeedbackText", levelBox.transform, dosFont, "PG 1/2  A/D:PAGE  CLICK SECTOR", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            levelFeedback.rectTransform.anchorMin = levelFeedback.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            levelFeedback.rectTransform.anchoredPosition = new Vector2(0f, -96f);
            levelFeedback.rectTransform.sizeDelta = new Vector2(580f, 24f);

            Button prevPageBtn = CreateMenuButton("PrevPageButton", levelBox.transform, dosFont, whiteSq, "< PREV", new Vector2(-190f, -132f), 132f, 32f);
            Button levelBackBtn = CreateMenuButton("LevelBackButton", levelBox.transform, dosFont, whiteSq, "BACK", new Vector2(0f, -132f), 140f, 32f);
            Button nextPageBtn = CreateMenuButton("NextPageButton", levelBox.transform, dosFont, whiteSq, "NEXT >", new Vector2(190f, -132f), 132f, 32f);
            levelPanel.SetActive(false);

            // --- SETTINGS PANEL ---
            GameObject settingsPanel = CreateUiObject("SettingsPanel", root);
            StretchFull(settingsPanel.GetComponent<RectTransform>());
            Image settingsMask = settingsPanel.AddComponent<Image>();
            settingsMask.sprite = whiteSq;
            settingsMask.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0.78f);

            GameObject settingsBox = CreateBorderedBox("SettingsWindow", settingsPanel.transform, whiteSq, 580f, 344f);

            Text settingsHeader = CreateText("SettingsHeader", settingsBox.transform, dosFont, "== SYSTEM SETTINGS ==", 16, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
            settingsHeader.rectTransform.anchorMin = settingsHeader.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            settingsHeader.rectTransform.anchoredPosition = new Vector2(0f, 132f);
            settingsHeader.rectTransform.sizeDelta = new Vector2(460f, 28f);

            CrtSlider musicSlider = CreateLabeledCrtSlider("MusicSlider", settingsBox.transform, dosFont, whiteSq, "MUSIC", new Vector2(0f, 84f), 460f, out Text musicValText);
            CrtSlider sfxSlider = CreateLabeledCrtSlider("SfxSlider", settingsBox.transform, dosFont, whiteSq, "SFX", new Vector2(0f, 42f), 460f, out Text sfxValText);

            Button crtToggleBtn = CreateMenuButton("CrtToggleButton", settingsBox.transform, dosFont, whiteSq, "CRT FX: ON", new Vector2(-132f, -10f), 244f, 36f, out Text crtToggleLbl);
            Button shakeToggleBtn = CreateMenuButton("ShakeToggleButton", settingsBox.transform, dosFont, whiteSq, "SHAKE: ON", new Vector2(132f, -10f), 244f, 36f, out Text shakeToggleLbl);

            Button unlockAllBtn = CreateMenuButton("UnlockAllButton", settingsBox.transform, dosFont, whiteSq, "UNLOCK ALL", new Vector2(-132f, -66f), 244f, 36f, out Text unlockAllLbl);
            unlockAllLbl.color = RetroPalette.PhosphorMain;
            Button resetBtn = CreateMenuButton("ResetProgressButton", settingsBox.transform, dosFont, whiteSq, "RESET PROGRESS", new Vector2(132f, -66f), 244f, 36f, out Text resetLbl);
            resetLbl.color = RetroPalette.AmberAccent;

            Button settingsBackBtn = CreateMenuButton("SettingsBackButton", settingsBox.transform, dosFont, whiteSq, "BACK", new Vector2(0f, -124f), 200f, 36f);
            settingsPanel.SetActive(false);

            // --- LEVEL EDITOR PANEL (built procedurally by LevelEditorController) ---
            GameObject levelEditorPanel = CreateUiObject("LevelEditorPanel", root);
            StretchFull(levelEditorPanel.GetComponent<RectTransform>());
            levelEditorPanel.SetActive(false);

            // --- FADE OVERLAY ---
            GameObject fadeGo = CreateUiObject("FadeOverlay", root);
            StretchFull(fadeGo.GetComponent<RectTransform>());
            Image fadeImg = fadeGo.AddComponent<Image>();
            fadeImg.sprite = whiteSq;
            fadeImg.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0f);
            fadeImg.raycastTarget = false;

            SetLayerRecursive(rig.InScreenCanvasGo, 5);

            // Wire MainMenuController
            MainMenuController mm = rig.InScreenCanvasGo.AddComponent<MainMenuController>();
            SetRef(mm, "_mainMenuPanel", mainMenuPanel);
            SetRef(mm, "_levelSelectPanel", levelPanel);
            SetRef(mm, "_settingsPanel", settingsPanel);
            SetRef(mm, "_mascotImage", mascotImg);
            SetRef(mm, "_mascotIdle0", mascotIdle0);
            SetRef(mm, "_mascotIdle1", mascotIdle1);
            SetRef(mm, "_startButton", startBtn);
            SetRef(mm, "_editorButton", editorBtn);
            SetRef(mm, "_settingsButton", settingsBtn);
            SetRef(mm, "_quitButton", quitBtn);
            SetRef(mm, "_progressFooterText", progressFooter);
            SetRef(mm, "_levelSelectHeaderText", levelHeader);
            SetRef(mm, "_levelFeedbackText", levelFeedback);
            SetRef(mm, "_prevPageButton", prevPageBtn);
            SetRef(mm, "_nextPageButton", nextPageBtn);
            SetRef(mm, "_levelBackButton", levelBackBtn);
            SetRef(mm, "_playIconSprite", playIcon);
            SetRef(mm, "_checkIconSprite", checkIcon);
            SetRef(mm, "_lockIconSprite", lockIcon);
            SetRef(mm, "_starFilledSprite", starFilledIcon);
            SetRef(mm, "_starEmptySprite", starEmptyIcon);
            SetRef(mm, "_musicSlider", musicSlider);
            SetRef(mm, "_musicValueText", musicValText);
            SetRef(mm, "_sfxSlider", sfxSlider);
            SetRef(mm, "_sfxValueText", sfxValText);
            SetRef(mm, "_crtToggleButton", crtToggleBtn);
            SetRef(mm, "_crtToggleLabel", crtToggleLbl);
            SetRef(mm, "_shakeToggleButton", shakeToggleBtn);
            SetRef(mm, "_shakeToggleLabel", shakeToggleLbl);
            SetRef(mm, "_unlockAllButton", unlockAllBtn);
            SetRef(mm, "_unlockAllLabel", unlockAllLbl);
            SetRef(mm, "_resetProgressButton", resetBtn);
            SetRef(mm, "_resetProgressLabel", resetLbl);
            SetRef(mm, "_settingsBackButton", settingsBackBtn);
            SetRef(mm, "_fadeOverlay", fadeImg);
            SetRef(mm, "_bezel", rig.BezelCtrl);

            // Assign _levelRows array via SerializedObject
            SerializedObject mmSo = new SerializedObject(mm);
            SerializedProperty rowsProp = mmSo.FindProperty("_levelRows");
            if (rowsProp != null && rowsProp.isArray)
            {
                rowsProp.arraySize = rows.Length;
                for (int i = 0; i < rows.Length; i++)
                {
                    SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("RowButton").objectReferenceValue = rows[i].RowButton;
                    elem.FindPropertyRelative("BorderImage").objectReferenceValue = rows[i].BorderImage;
                    elem.FindPropertyRelative("FillImage").objectReferenceValue = rows[i].FillImage;
                    elem.FindPropertyRelative("IconImage").objectReferenceValue = rows[i].IconImage;
                    elem.FindPropertyRelative("TitleText").objectReferenceValue = rows[i].TitleText;
                    elem.FindPropertyRelative("StatusText").objectReferenceValue = rows[i].StatusText;
                    SerializedProperty starsProp = elem.FindPropertyRelative("StarIcons");
                    if (starsProp != null && starsProp.isArray && rows[i].StarIcons != null)
                    {
                        starsProp.arraySize = rows[i].StarIcons.Length;
                        for (int s = 0; s < rows[i].StarIcons.Length; s++)
                        {
                            starsProp.GetArrayElementAtIndex(s).objectReferenceValue = rows[i].StarIcons[s];
                        }
                    }
                }
                mmSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            Debug.Log("[BotRush] MainMenu.unity assembled and saved cleanly.");
        }

        private static void BuildSampleScene()
        {
            PhysicsMaterial2D noFriction = EnsureNoFrictionMaterial();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SharedSceneRig rig = BuildSharedRig(
                "A/D:MOVE  SPACE:JUMP S+SPC:DROP\nW/S+SHIFT/K:8-DASH  R:TRY  ESC",
                includeCameraRig: true,
                includeParallax: false);

            Font dosFont = rig.DosFont;
            Sprite whiteSq = rig.WhiteSq;
            Transform root = rig.InScreenCanvasGo.transform;
            Sprite gearIcon = LoadSprite("Sprite_GearIcon");
            Sprite starIcon = LoadSprite("Sprite_StarIcon");

            // --- HUD PANEL (zero-overlap layout inside 712x26 bar) ---
            GameObject hudPanel = CreateUiObject("HudPanel", root);
            RectTransform hudRt = hudPanel.GetComponent<RectTransform>();
            hudRt.anchorMin = new Vector2(0f, 1f);
            hudRt.anchorMax = new Vector2(1f, 1f);
            hudRt.pivot = new Vector2(0.5f, 1f);
            hudRt.anchoredPosition = new Vector2(0f, -8f);
            hudRt.sizeDelta = new Vector2(-56f, 26f);
            Image hudBg = hudPanel.AddComponent<Image>();
            hudBg.sprite = whiteSq;
            hudBg.color = RetroPalette.HudBackdrop;
            hudBg.raycastTarget = false;

            AddHorizontalRule(hudPanel.transform, "HudBottomLine", 0f, RetroPalette.PhosphorDark, whiteSq);

            Text hudSector = CreateText("HudSectorText", hudPanel.transform, dosFont, "S01/08", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleLeft);
            hudSector.rectTransform.anchorMin = new Vector2(0.00f, 0f);
            hudSector.rectTransform.anchorMax = new Vector2(0.17f, 1f);
            hudSector.rectTransform.offsetMin = new Vector2(8f, 0f);
            hudSector.rectTransform.offsetMax = Vector2.zero;

            GameObject hudStarGroup = CreateUiObject("HudStarGroup", hudPanel.transform);
            RectTransform hsgRt = hudStarGroup.GetComponent<RectTransform>();
            hsgRt.anchorMin = new Vector2(0.17f, 0f);
            hsgRt.anchorMax = new Vector2(0.31f, 1f);
            hsgRt.offsetMin = Vector2.zero;
            hsgRt.offsetMax = Vector2.zero;

            GameObject hudStarIconGo = CreateUiObject("HudStarIcon", hudStarGroup.transform);
            RectTransform hsiRt = hudStarIconGo.GetComponent<RectTransform>();
            hsiRt.anchorMin = hsiRt.anchorMax = new Vector2(0f, 0.5f);
            hsiRt.pivot = new Vector2(0f, 0.5f);
            hsiRt.anchoredPosition = new Vector2(6f, 0f);
            hsiRt.sizeDelta = new Vector2(14f, 14f);
            Image hudStarIcon = hudStarIconGo.AddComponent<Image>();
            hudStarIcon.sprite = starIcon;
            hudStarIcon.color = RetroPalette.AmberAccent;
            hudStarIcon.raycastTarget = false;

            Text hudStarText = CreateText("HudStarText", hudStarGroup.transform, dosFont, "0/3", 16, RetroPalette.AmberAccent, TextAnchor.MiddleLeft);
            hudStarText.rectTransform.anchorMin = new Vector2(0f, 0f);
            hudStarText.rectTransform.anchorMax = new Vector2(1f, 1f);
            hudStarText.rectTransform.offsetMin = new Vector2(24f, 0f);
            hudStarText.rectTransform.offsetMax = Vector2.zero;

            Text hudTime = CreateText("HudTimeText", hudPanel.transform, dosFont, "00:00.00", 16, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            hudTime.rectTransform.anchorMin = new Vector2(0.31f, 0f);
            hudTime.rectTransform.anchorMax = new Vector2(0.52f, 1f);
            hudTime.rectTransform.offsetMin = Vector2.zero;
            hudTime.rectTransform.offsetMax = Vector2.zero;

            Text hudStatus = CreateText("HudStatusText", hudPanel.transform, dosFont, "ERR:000 D:OK", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleRight);
            hudStatus.rectTransform.anchorMin = new Vector2(0.52f, 0f);
            hudStatus.rectTransform.anchorMax = new Vector2(0.86f, 1f);
            hudStatus.rectTransform.offsetMin = Vector2.zero;
            hudStatus.rectTransform.offsetMax = new Vector2(-6f, 0f);

            // Clickable HUD Settings button with 1px phosphor border, pixel gear icon + SET label
            GameObject hudSetBorderGo = CreateUiObject("HudSettingsBorder", hudPanel.transform);
            RectTransform hsbRt = hudSetBorderGo.GetComponent<RectTransform>();
            hsbRt.anchorMin = new Vector2(0.87f, 0f);
            hsbRt.anchorMax = new Vector2(1.00f, 1f);
            hsbRt.offsetMin = new Vector2(0f, 2f);
            hsbRt.offsetMax = new Vector2(-4f, -2f);
            Image hsbImg = hudSetBorderGo.AddComponent<Image>();
            hsbImg.sprite = whiteSq;
            hsbImg.color = RetroPalette.PhosphorMain;
            hsbImg.raycastTarget = false;

            GameObject hudSetGo = CreateUiObject("HudSettingsButton", hudSetBorderGo.transform);
            RectTransform hsRt = hudSetGo.GetComponent<RectTransform>();
            StretchFull(hsRt);
            hsRt.offsetMin = new Vector2(1f, 1f);
            hsRt.offsetMax = new Vector2(-1f, -1f);
            Image hsImg = hudSetGo.AddComponent<Image>();
            hsImg.sprite = whiteSq;
            hsImg.color = Color.white;
            Button hudSettingsBtn = hudSetGo.AddComponent<Button>();
            Navigation hudNav = hudSettingsBtn.navigation;
            hudNav.mode = Navigation.Mode.None;
            hudSettingsBtn.navigation = hudNav;
            hudSettingsBtn.targetGraphic = hsImg;
            ColorBlock hcb = hudSettingsBtn.colors;
            hcb.normalColor = RetroPalette.BgCodeDim;
            hcb.highlightedColor = RetroPalette.PhosphorDark;
            hcb.selectedColor = RetroPalette.PhosphorDark;
            hcb.pressedColor = RetroPalette.PhosphorMain;
            hcb.fadeDuration = 0.06f;
            hudSettingsBtn.colors = hcb;

            GameObject gearGo = CreateUiObject("GearIcon", hudSetGo.transform);
            RectTransform gearRt = gearGo.GetComponent<RectTransform>();
            gearRt.anchorMin = gearRt.anchorMax = new Vector2(0f, 0.5f);
            gearRt.pivot = new Vector2(0f, 0.5f);
            gearRt.anchoredPosition = new Vector2(7f, 0f);
            gearRt.sizeDelta = new Vector2(14f, 14f);
            Image gearImg = gearGo.AddComponent<Image>();
            gearImg.sprite = gearIcon;
            gearImg.color = RetroPalette.PhosphorBright;
            gearImg.raycastTarget = false;

            Text hsLabel = CreateText("Label", hudSetGo.transform, dosFont, "SET", 16, RetroPalette.PhosphorBright, TextAnchor.MiddleLeft);
            hsLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            hsLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            hsLabel.rectTransform.offsetMin = new Vector2(27f, 0f);
            hsLabel.rectTransform.offsetMax = new Vector2(-4f, 0f);

            // --- MILESTONE BANNER ---
            GameObject bannerRoot = CreateUiObject("BannerRoot", root);
            RectTransform banRt = bannerRoot.GetComponent<RectTransform>();
            banRt.anchorMin = banRt.anchorMax = new Vector2(0.5f, 1f);
            banRt.pivot = new Vector2(0.5f, 1f);
            banRt.anchoredPosition = new Vector2(0f, -44f);
            banRt.sizeDelta = new Vector2(560f, 38f);
            Image banBorder = bannerRoot.AddComponent<Image>();
            banBorder.sprite = whiteSq;
            banBorder.color = RetroPalette.PhosphorMain;
            banBorder.raycastTarget = false;

            GameObject banInner = CreateUiObject("BannerInner", bannerRoot.transform);
            RectTransform banInRt = banInner.GetComponent<RectTransform>();
            StretchFull(banInRt);
            banInRt.offsetMin = new Vector2(2f, 2f);
            banInRt.offsetMax = new Vector2(-2f, -2f);
            Image banBg = banInner.AddComponent<Image>();
            banBg.sprite = whiteSq;
            banBg.color = RetroPalette.PanelBackdrop;
            banBg.raycastTarget = false;

            Text banText = CreateText("BannerText", banInner.transform, dosFont, "SECTOR 01 // BOOT_SECTOR", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            StretchFull(banText.rectTransform);
            bannerRoot.SetActive(false);

            // --- PAUSE / SETTINGS PANEL (560x392 box, zero overlap) ---
            GameObject pausePanel = CreateUiObject("PausePanel", root);
            StretchFull(pausePanel.GetComponent<RectTransform>());
            Image pauseMask = pausePanel.AddComponent<Image>();
            pauseMask.sprite = whiteSq;
            pauseMask.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0.74f);

            GameObject pauseBox = CreateBorderedBox("PauseWindow", pausePanel.transform, whiteSq, 560f, 392f);
            Text pauseHeader = CreateText("PauseHeader", pauseBox.transform, dosFont, "== SETTINGS // PAUSED ==", 16, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
            pauseHeader.rectTransform.anchorMin = pauseHeader.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            pauseHeader.rectTransform.anchoredPosition = new Vector2(0f, 162f);
            pauseHeader.rectTransform.sizeDelta = new Vector2(460f, 28f);

            CrtSlider musicSlider = CreateLabeledCrtSlider("MusicSlider", pauseBox.transform, dosFont, whiteSq, "MUSIC", new Vector2(0f, 122f), 420f, out Text musicValText);
            CrtSlider sfxSlider = CreateLabeledCrtSlider("SfxSlider", pauseBox.transform, dosFont, whiteSq, "SFX", new Vector2(0f, 84f), 420f, out Text sfxValText);

            Button crtToggleBtn = CreateMenuButton("CrtToggleButton", pauseBox.transform, dosFont, whiteSq, "CRT FX: ON", new Vector2(-108f, 38f), 204f, 34f, out Text crtToggleLbl);
            Button shakeToggleBtn = CreateMenuButton("ShakeToggleButton", pauseBox.transform, dosFont, whiteSq, "SHAKE: ON", new Vector2(108f, 38f), 204f, 34f, out Text shakeToggleLbl);

            Button resumeBtn = CreateMenuButton("ResumeButton", pauseBox.transform, dosFont, whiteSq, "RESUME", new Vector2(0f, -12f), 300f, 34f);
            Button restartBtn = CreateMenuButton("RestartSectorButton", pauseBox.transform, dosFont, whiteSq, "RESTART SECTOR", new Vector2(0f, -52f), 300f, 34f);
            Button pauseTitleBtn = CreateMenuButton("PauseTitleButton", pauseBox.transform, dosFont, whiteSq, "MAIN MENU", new Vector2(0f, -92f), 300f, 34f);

            Text pauseControlsHelp = CreateText(
                "PauseControlsHelp",
                pauseBox.transform,
                dosFont,
                "A/D:MOVE  W/S:AIM DASH  SHIFT/K\nSPACE:JUMP  S+SPC:DROP  R:RETRY",
                16,
                RetroPalette.PhosphorMain,
                TextAnchor.MiddleCenter);
            pauseControlsHelp.lineSpacing = 1.15f;
            pauseControlsHelp.rectTransform.anchorMin = pauseControlsHelp.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            pauseControlsHelp.rectTransform.anchoredPosition = new Vector2(0f, -146f);
            pauseControlsHelp.rectTransform.sizeDelta = new Vector2(520f, 44f);
            pausePanel.SetActive(false);

            // --- ENDED PANEL ---
            GameObject endedPanel = CreateUiObject("EndedPanel", root);
            StretchFull(endedPanel.GetComponent<RectTransform>());
            Image endedMask = endedPanel.AddComponent<Image>();
            endedMask.sprite = whiteSq;
            endedMask.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0.80f);

            GameObject endedBox = CreateBorderedBox("EndedWindow", endedPanel.transform, whiteSq, 560f, 336f);
            Text endedHeader = CreateText("EndedHeader", endedBox.transform, dosFont, "=== EXECUTION COMPLETE ===", 16, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            endedHeader.rectTransform.anchorMin = endedHeader.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            endedHeader.rectTransform.anchoredPosition = new Vector2(0f, -36f);
            endedHeader.rectTransform.sizeDelta = new Vector2(510f, 30f);

            Text endedStats = CreateText("EndedStatsText", endedBox.transform, dosFont, "TIME    : 00:00.00\nSTARS   : 0/24\nCRASHES : 000", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            endedStats.rectTransform.anchorMin = endedStats.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            endedStats.rectTransform.anchoredPosition = new Vector2(0f, 52f);
            endedStats.rectTransform.sizeDelta = new Vector2(460f, 76f);

            Text endedBest = CreateText("EndedBestText", endedBox.transform, dosFont, "BEST    : 00:00.00", 16, RetroPalette.PhosphorMain, TextAnchor.MiddleCenter);
            endedBest.rectTransform.anchorMin = endedBest.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            endedBest.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            endedBest.rectTransform.sizeDelta = new Vector2(510f, 28f);

            Text endedRank = CreateText("EndedRankText", endedBox.transform, dosFont, "RANK: S", 24, RetroPalette.AmberBright, TextAnchor.MiddleCenter);
            endedRank.rectTransform.anchorMin = endedRank.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            endedRank.rectTransform.anchoredPosition = new Vector2(0f, -52f);
            endedRank.rectTransform.sizeDelta = new Vector2(510f, 36f);

            Button playAgainBtn = CreateMenuButton("PlayAgainButton", endedBox.transform, dosFont, whiteSq, "[SPC] RETRY", new Vector2(-134f, -116f), 256f, 36f);
            Button endedTitleBtn = CreateMenuButton("EndedTitleButton", endedBox.transform, dosFont, whiteSq, "[ESC] MENU", new Vector2(134f, -116f), 256f, 36f);
            endedPanel.SetActive(false);

            // --- LEVEL EDITOR PANEL (built procedurally by LevelEditorController) ---
            GameObject levelEditorPanel = CreateUiObject("LevelEditorPanel", root);
            StretchFull(levelEditorPanel.GetComponent<RectTransform>());
            levelEditorPanel.SetActive(false);

            // --- FADE OVERLAY ---
            GameObject fadeGo = CreateUiObject("FadeOverlay", root);
            StretchFull(fadeGo.GetComponent<RectTransform>());
            Image fadeImg = fadeGo.AddComponent<Image>();
            fadeImg.sprite = whiteSq;
            fadeImg.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0f);
            fadeImg.raycastTarget = false;

            SetLayerRecursive(rig.InScreenCanvasGo, 5);

            TerminalUIController uiCtrl = rig.InScreenCanvasGo.AddComponent<TerminalUIController>();
            SetRef(uiCtrl, "_hudPanel", hudPanel);
            SetRef(uiCtrl, "_pausePanel", pausePanel);
            SetRef(uiCtrl, "_endedPanel", endedPanel);
            SetRef(uiCtrl, "_hudSectorText", hudSector);
            SetRef(uiCtrl, "_hudStarIcon", hudStarIcon);
            SetRef(uiCtrl, "_hudStarText", hudStarText);
            SetRef(uiCtrl, "_hudTimeText", hudTime);
            SetRef(uiCtrl, "_hudStatusText", hudStatus);
            SetRef(uiCtrl, "_hudSettingsButton", hudSettingsBtn);
            SetRef(uiCtrl, "_bannerRoot", bannerRoot);
            SetRef(uiCtrl, "_bannerBorderImage", banBorder);
            SetRef(uiCtrl, "_bannerText", banText);
            SetRef(uiCtrl, "_fadeOverlay", fadeImg);
            SetRef(uiCtrl, "_resumeButton", resumeBtn);
            SetRef(uiCtrl, "_restartSectorButton", restartBtn);
            SetRef(uiCtrl, "_pauseTitleButton", pauseTitleBtn);
            SetRef(uiCtrl, "_musicSlider", musicSlider);
            SetRef(uiCtrl, "_sfxSlider", sfxSlider);
            SetRef(uiCtrl, "_musicValueText", musicValText);
            SetRef(uiCtrl, "_sfxValueText", sfxValText);
            SetRef(uiCtrl, "_crtToggleButton", crtToggleBtn);
            SetRef(uiCtrl, "_crtToggleLabel", crtToggleLbl);
            SetRef(uiCtrl, "_shakeToggleButton", shakeToggleBtn);
            SetRef(uiCtrl, "_shakeToggleLabel", shakeToggleLbl);
            SetRef(uiCtrl, "_endedHeaderText", endedHeader);
            SetRef(uiCtrl, "_endedStatsText", endedStats);
            SetRef(uiCtrl, "_endedBestText", endedBest);
            SetRef(uiCtrl, "_endedRankText", endedRank);
            SetRef(uiCtrl, "_playAgainButton", playAgainBtn);
            SetRef(uiCtrl, "_playAgainButtonLabel", playAgainBtn.GetComponentInChildren<Text>());
            SetRef(uiCtrl, "_endedTitleButton", endedTitleBtn);

            // --- PLAYER ---
            GameObject playerGo = new GameObject("Player");
            playerGo.layer = LayerPlayer;
            playerGo.transform.position = new Vector3(3f, 4f, 0f);

            Rigidbody2D rb = playerGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
            rb.sharedMaterial = noFriction;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            BoxCollider2D col = playerGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.60f, 0.78f);
            col.edgeRadius = 0.04f;
            col.offset = new Vector2(0f, -0.05f);
            col.sharedMaterial = noFriction;

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.layer = LayerPlayer;
            visualRoot.transform.SetParent(playerGo.transform, false);
            SpriteRenderer playerSr = visualRoot.AddComponent<SpriteRenderer>();
            playerSr.sprite = LoadSprite("Player_Idle0");
            playerSr.sortingOrder = 15;

            RetroPlayerController playerCtrl = playerGo.AddComponent<RetroPlayerController>();
            SetRef(playerCtrl, "_visualRoot", visualRoot.transform);
            SetRef(playerCtrl, "_visualRenderer", playerSr);
            SetRef(playerCtrl, "_idle0", LoadSprite("Player_Idle0"));
            SetRef(playerCtrl, "_idle1", LoadSprite("Player_Idle1"));
            SetRef(playerCtrl, "_jumpSprite", LoadSprite("Player_Jump"));
            SetRef(playerCtrl, "_fallSprite", LoadSprite("Player_Fall"));
            SetRef(playerCtrl, "_wallSprite", LoadSprite("Player_Wall"));
            SetRef(playerCtrl, "_dashSprite", LoadSprite("Player_Dash"));
            SetSpriteArray(playerCtrl, "_runFrames", new[]
            {
                LoadSprite("Player_Run0"),
                LoadSprite("Player_Run1"),
                LoadSprite("Player_Run2"),
                LoadSprite("Player_Run3")
            });

            SerializedObject pSo = new SerializedObject(playerCtrl);
            SerializedProperty gmProp = pSo.FindProperty("_groundMask");
            if (gmProp != null) gmProp.intValue = 1 << LayerGround;
            pSo.ApplyModifiedPropertiesWithoutUndo();

            SetRef(rig.CameraRig, "_target", playerGo.transform);

            // --- GAME SYSTEMS (NOTE: AudioManager is a separate root object!) ---
            GameObject systemsGo = new GameObject("GameSystems");

            SectorBuilder sectorBuilder = systemsGo.AddComponent<SectorBuilder>();
            SetRef(sectorBuilder, "_solidTopSprite", LoadSprite("Tile_SolidTop"));
            SetRef(sectorBuilder, "_solidBodySprite", LoadSprite("Tile_SolidBody"));
            SetRef(sectorBuilder, "_codeBlockASprite", LoadSprite("Tile_CodeBlockA"));
            SetRef(sectorBuilder, "_codeBlockBSprite", LoadSprite("Tile_CodeBlockB"));
            SetRef(sectorBuilder, "_oneWayPlatformSprite", LoadSprite("Tile_OneWayPlatform"));
            SetRef(sectorBuilder, "_movingPlatformSprite", LoadSprite("Tile_MovingPlatform"));
            SetRef(sectorBuilder, "_crumbleSprite", LoadSprite("Tile_Crumble"));
            SetRef(sectorBuilder, "_crumbleWarnSprite", LoadSprite("Tile_CrumbleWarn"));
            SetRef(sectorBuilder, "_bounceIdleSprite", LoadSprite("Tile_BouncePad"));
            SetRef(sectorBuilder, "_bouncePressedSprite", LoadSprite("Tile_BouncePadPressed"));
            SetRef(sectorBuilder, "_dashNodeSprite", LoadSprite("Sprite_DashNode"));
            SetRef(sectorBuilder, "_spikeUpSprite", LoadSprite("Sprite_SpikeUp"));
            SetRef(sectorBuilder, "_checkpointOffSprite", LoadSprite("Sprite_CheckpointOff"));
            SetRef(sectorBuilder, "_checkpointOnSprite", LoadSprite("Sprite_CheckpointOn"));
            SetRef(sectorBuilder, "_exitGateSprite", LoadSprite("Sprite_ExitGate"));
            SetRef(sectorBuilder, "_turretSprite", LoadSprite("Sprite_Turret"));
            SetRef(sectorBuilder, "_turretWarnSprite", LoadSprite("Sprite_TurretWarn"));
            SetRef(sectorBuilder, "_projectileSprite", LoadSprite("Sprite_Projectile"));
            SetRef(sectorBuilder, "_lightningEmitterSprite", LoadSprite("Sprite_LightningEmitter"));
            SetRef(sectorBuilder, "_lightningBeam0Sprite", LoadSprite("Sprite_LightningBeam0"));
            SetRef(sectorBuilder, "_lightningBeam1Sprite", LoadSprite("Sprite_LightningBeam1"));
            SetRef(sectorBuilder, "_lightningWarnSprite", LoadSprite("Sprite_LightningWarn"));
            SetRef(sectorBuilder, "_patrolSawSprite", LoadSprite("Sprite_PatrolSaw"));
            SetRef(sectorBuilder, "_doorSwitchOffSprite", LoadSprite("Sprite_DoorSwitchOff"));
            SetRef(sectorBuilder, "_doorSwitchOnSprite", LoadSprite("Sprite_DoorSwitchOn"));
            SetRef(sectorBuilder, "_securityDoorSprite", LoadSprite("Sprite_SecurityDoor"));
            SetRef(sectorBuilder, "_starSprite", LoadSprite("Sprite_Star"));
            SetRef(sectorBuilder, "_playerSpawnSprite", LoadSprite("Player_Idle0"));
            SetRef(sectorBuilder, "_bossBody0Sprite", LoadSprite("Sprite_BossBody0"));
            SetRef(sectorBuilder, "_bossTorso0Sprite", LoadSprite("Sprite_BossTorso0"));
            SetRef(sectorBuilder, "_bossTorso1Sprite", LoadSprite("Sprite_BossTorso1"));
            SetRef(sectorBuilder, "_bossTorsoPowerDownSprite", LoadSprite("Sprite_BossTorsoPowerDown"));
            SetRef(sectorBuilder, "_bossTorsoDeadSprite", LoadSprite("Sprite_BossTorsoDead"));
            SetRef(sectorBuilder, "_bossSkullUpperSprite", LoadSprite("Sprite_BossSkullUpper"));
            SetRef(sectorBuilder, "_bossSkullPowerDownSprite", LoadSprite("Sprite_BossSkullPowerDown"));
            SetRef(sectorBuilder, "_bossSkullDeadSprite", LoadSprite("Sprite_BossSkullDead"));
            SetRef(sectorBuilder, "_bossJawSprite", LoadSprite("Sprite_BossSkullJaw"));
            SetRef(sectorBuilder, "_bossJawDeadSprite", LoadSprite("Sprite_BossSkullJawDead"));
            SetRef(sectorBuilder, "_bossArmUpperSprite", LoadSprite("Sprite_BossArmUpper"));
            SetRef(sectorBuilder, "_bossArmForeSprite", LoadSprite("Sprite_BossArmFore"));
            SetRef(sectorBuilder, "_bossHandSprite", LoadSprite("Sprite_BossHand"));
            SetRef(sectorBuilder, "_glowCircleSprite", LoadSprite("Sprite_GlowCircle"));
            SetRef(sectorBuilder, "_powerBreakerOffSprite", LoadSprite("Sprite_PowerBreakerOff"));
            SetRef(sectorBuilder, "_powerBreakerOnSprite", LoadSprite("Sprite_PowerBreakerOn"));

            RetroVfxManager vfx = systemsGo.AddComponent<RetroVfxManager>();
            SetRef(vfx, "_pixelSprite", LoadSprite("Particle_Pixel"));
            SetRef(vfx, "_zeroSprite", LoadSprite("Particle_Zero"));
            SetRef(vfx, "_oneSprite", LoadSprite("Particle_One"));
            SetRef(vfx, "_semiSprite", LoadSprite("Particle_Semi"));
            SetRef(vfx, "_sparkSprite", LoadSprite("Particle_Spark"));

            CodeParallaxBackground parallax = systemsGo.AddComponent<CodeParallaxBackground>();
            SetRef(parallax, "_gameCamera", rig.GameCam);
            SetRef(parallax, "_gridTexture", AssetDatabase.LoadAssetAtPath<Texture2D>($"{RetroAssetGenerator.SpritesDir}/Bg_GridTile.png"));
            SetRef(parallax, "_codeTexture", AssetDatabase.LoadAssetAtPath<Texture2D>($"{RetroAssetGenerator.SpritesDir}/Bg_CodeColumn.png"));
            SetRef(parallax, "_tiledBaseMaterial", rig.TiledMat);

            GameManager gm = systemsGo.AddComponent<GameManager>();
            LevelEditorController levelEditor = systemsGo.AddComponent<LevelEditorController>();
            SetRef(levelEditor, "_sectorBuilder", sectorBuilder);
            SetRef(levelEditor, "_gameManager", gm);
            SetRef(levelEditor, "_cameraRig", rig.CameraRig);
            SetRef(levelEditor, "_bezel", rig.BezelCtrl);
            SetRef(levelEditor, "_crtRaycaster", rig.CrtRaycaster);
            SetRef(levelEditor, "_parallax", parallax);
            SetRef(levelEditor, "_editorUiRoot", levelEditorPanel);
            SetRef(levelEditor, "_dosFont", dosFont);
            SetRef(levelEditor, "_whiteSquare", whiteSq);

            SetRef(gm, "_sectorBuilder", sectorBuilder);
            SetRef(gm, "_player", playerCtrl);
            SetRef(gm, "_cameraRig", rig.CameraRig);
            SetRef(gm, "_ui", uiCtrl);
            SetRef(gm, "_bezel", rig.BezelCtrl);
            SetRef(gm, "_levelEditor", levelEditor);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SampleScenePath);
            Debug.Log("[BotRush] SampleScene.unity assembled and saved cleanly.");
        }

        private static MainMenuController.LevelRowWidgets CreateLevelRow(
            string name,
            Transform parent,
            Font font,
            Sprite whiteSq,
            int index,
            float anchoredY,
            float rowHeight,
            Sprite playIcon,
            Sprite lockIcon,
            Sprite starEmptyIcon)
        {
            // Outer border container (also the root RectTransform shaken on locked click)
            GameObject borderGo = CreateUiObject(name, parent);
            RectTransform bRt = borderGo.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, anchoredY);
            bRt.sizeDelta = new Vector2(576f, rowHeight);
            Image borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = whiteSq;
            borderImg.color = index == 0 ? RetroPalette.PhosphorMain : RetroPalette.PhosphorDark;
            borderImg.raycastTarget = false;

            // Inner clickable button fill
            GameObject fillGo = CreateUiObject("ButtonFill", borderGo.transform);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            StretchFull(fRt);
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = whiteSq;
            fillImg.color = Color.white;

            Button btn = fillGo.AddComponent<Button>();
            btn.targetGraphic = fillImg;

            // Icon (24x24)
            GameObject iconGo = CreateUiObject("Icon", fillGo.transform);
            RectTransform iRt = iconGo.GetComponent<RectTransform>();
            iRt.anchorMin = iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(14f, 0f);
            iRt.sizeDelta = new Vector2(24f, 24f);
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = index == 0 ? playIcon : lockIcon;
            iconImg.color = index == 0 ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent;
            iconImg.raycastTarget = false;

            string titleStr = $"{(index + 1):00} {SectorBuilder.GetStaticSectorShortName(index)}";
            Text titleTxt = CreateText("TitleText", fillGo.transform, font, titleStr, 16,
                index == 0 ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark, TextAnchor.MiddleLeft);
            titleTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            titleTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleTxt.rectTransform.offsetMin = new Vector2(52f, 0f);
            titleTxt.rectTransform.offsetMax = new Vector2(-220f, 0f);

            // 3 compact 16x16 star icons between TitleText and StatusText (zero overlap)
            Image[] starIcons = new Image[LevelProgressManager.StarsPerSector];
            float[] starOffsets = { -200f, -180f, -160f };
            for (int s = 0; s < starIcons.Length; s++)
            {
                GameObject starGo = CreateUiObject($"Star_{s}", fillGo.transform);
                RectTransform sRt = starGo.GetComponent<RectTransform>();
                sRt.anchorMin = sRt.anchorMax = new Vector2(1f, 0.5f);
                sRt.pivot = new Vector2(1f, 0.5f);
                sRt.anchoredPosition = new Vector2(starOffsets[s], 0f);
                sRt.sizeDelta = new Vector2(16f, 16f);
                Image sImg = starGo.AddComponent<Image>();
                sImg.sprite = starEmptyIcon;
                sImg.color = index == 0 ? RetroPalette.PhosphorDark : RetroPalette.WithAlpha(RetroPalette.PhosphorDark, 0.45f);
                sImg.raycastTarget = false;
                starIcons[s] = sImg;
            }

            Text statusTxt = CreateText("StatusText", fillGo.transform, font,
                index == 0 ? "[PLAY]" : "[LOCKED]", 16,
                index == 0 ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent, TextAnchor.MiddleRight);
            statusTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
            statusTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            statusTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
            statusTxt.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            statusTxt.rectTransform.sizeDelta = new Vector2(136f, 0f);

            return new MainMenuController.LevelRowWidgets
            {
                RowButton = btn,
                BorderImage = borderImg,
                FillImage = fillImg,
                IconImage = iconImg,
                TitleText = titleTxt,
                StarIcons = starIcons,
                StatusText = statusTxt
            };
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.productName = "Bot Rush";

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets != null && assets.Length > 0)
            {
                SerializedObject tm = new SerializedObject(assets[0]);
                SerializedProperty layers = tm.FindProperty("layers");
                if (layers != null)
                {
                    layers.GetArrayElementAtIndex(LayerGround).stringValue = "Ground";
                    layers.GetArrayElementAtIndex(LayerHazard).stringValue = "Hazard";
                    layers.GetArrayElementAtIndex(LayerPlayer).stringValue = "Player";
                    layers.GetArrayElementAtIndex(LayerMonitorFrame).stringValue = "MonitorFrame";
                    tm.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            QualitySettings.antiAliasing = 0;
            Time.fixedDeltaTime = 1f / 60f;
            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
        }

        private static PhysicsMaterial2D EnsureNoFrictionMaterial()
        {
            PhysicsMaterial2D mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionMatPath);
            if (mat == null)
            {
                mat = new PhysicsMaterial2D("PlayerNoFriction")
                {
                    friction = 0f,
                    bounciness = 0f
                };
                AssetDatabase.CreateAsset(mat, NoFrictionMatPath);
            }
            else
            {
                mat.friction = 0f;
                mat.bounciness = 0f;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Sprite LoadSprite(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{RetroAssetGenerator.SpritesDir}/{name}.png");
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void AddHorizontalRule(Transform parent, string name, float anchorY, Color color, Sprite whiteSq)
        {
            GameObject line = CreateUiObject(name, parent);
            RectTransform rt = line.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, anchorY);
            rt.anchorMax = new Vector2(1f, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.sizeDelta = new Vector2(0f, 1f);
            Image img = line.AddComponent<Image>();
            img.sprite = whiteSq;
            img.color = color;
            img.raycastTarget = false;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Text CreateText(
            string name,
            Transform parent,
            Font font,
            string content,
            int fontSize,
            Color color,
            TextAnchor align)
        {
            GameObject go = CreateUiObject(name, parent);
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static GameObject CreateBorderedBox(string name, Transform parent, Sprite whiteSq, float w, float h)
        {
            GameObject outer = CreateUiObject(name, parent);
            RectTransform outerRt = outer.GetComponent<RectTransform>();
            outerRt.anchorMin = outerRt.anchorMax = new Vector2(0.5f, 0.5f);
            outerRt.sizeDelta = new Vector2(w, h);
            Image outerImg = outer.AddComponent<Image>();
            outerImg.sprite = whiteSq;
            outerImg.color = RetroPalette.PhosphorMain;

            GameObject mid = CreateUiObject("MidBorder", outer.transform);
            RectTransform midRt = mid.GetComponent<RectTransform>();
            StretchFull(midRt);
            midRt.offsetMin = new Vector2(3f, 3f);
            midRt.offsetMax = new Vector2(-3f, -3f);
            Image midImg = mid.AddComponent<Image>();
            midImg.sprite = whiteSq;
            midImg.color = RetroPalette.ScreenBg;

            GameObject innerBorder = CreateUiObject("InnerBorder", mid.transform);
            RectTransform ibRt = innerBorder.GetComponent<RectTransform>();
            StretchFull(ibRt);
            ibRt.offsetMin = new Vector2(2f, 2f);
            ibRt.offsetMax = new Vector2(-2f, -2f);
            Image ibImg = innerBorder.AddComponent<Image>();
            ibImg.sprite = whiteSq;
            ibImg.color = RetroPalette.PhosphorDark;

            GameObject fill = CreateUiObject("Fill", innerBorder.transform);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            StretchFull(fRt);
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            Image fImg = fill.AddComponent<Image>();
            fImg.sprite = whiteSq;
            fImg.color = RetroPalette.PanelBackdrop;

            return fill;
        }

        private static Button CreateBorderedMenuButton(
            string name,
            Transform parent,
            Font font,
            Sprite whiteSq,
            string label,
            Vector2 anchoredPos,
            float w,
            float h,
            Color borderCol,
            Color textCol)
        {
            GameObject borderGo = CreateUiObject(name + "_Border", parent);
            RectTransform bRt = borderGo.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = anchoredPos;
            bRt.sizeDelta = new Vector2(w, h);
            Image borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = whiteSq;
            borderImg.color = borderCol;
            borderImg.raycastTarget = false;

            GameObject go = CreateUiObject(name, borderGo.transform);
            RectTransform rt = go.GetComponent<RectTransform>();
            StretchFull(rt);
            rt.offsetMin = new Vector2(2f, 2f);
            rt.offsetMax = new Vector2(-2f, -2f);

            Image img = go.AddComponent<Image>();
            img.sprite = whiteSq;
            img.color = Color.white;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = RetroPalette.BgCodeDim;
            cb.highlightedColor = RetroPalette.PhosphorDark;
            cb.selectedColor = RetroPalette.PhosphorDark;
            cb.pressedColor = RetroPalette.PhosphorMain;
            cb.fadeDuration = 0.06f;
            btn.colors = cb;

            Text t = CreateText("Label", go.transform, font, label, 16, textCol, TextAnchor.MiddleCenter);
            StretchFull(t.rectTransform);
            return btn;
        }

        private static Button CreateMenuButton(
            string name,
            Transform parent,
            Font font,
            Sprite whiteSq,
            string label,
            Vector2 anchoredPos,
            float w,
            float h)
        {
            return CreateMenuButton(name, parent, font, whiteSq, label, anchoredPos, w, h, out _);
        }

        private static Button CreateMenuButton(
            string name,
            Transform parent,
            Font font,
            Sprite whiteSq,
            string label,
            Vector2 anchoredPos,
            float w,
            float h,
            out Text labelText)
        {
            GameObject borderGo = CreateUiObject(name + "_Border", parent);
            RectTransform bRt = borderGo.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = anchoredPos;
            bRt.sizeDelta = new Vector2(w, h);
            Image borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = whiteSq;
            borderImg.color = RetroPalette.PhosphorDark;
            borderImg.raycastTarget = false;

            GameObject go = CreateUiObject(name, borderGo.transform);
            RectTransform rt = go.GetComponent<RectTransform>();
            StretchFull(rt);
            rt.offsetMin = new Vector2(1f, 1f);
            rt.offsetMax = new Vector2(-1f, -1f);

            Image img = go.AddComponent<Image>();
            img.sprite = whiteSq;
            img.color = Color.white;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = RetroPalette.BgCodeDim;
            cb.highlightedColor = RetroPalette.PhosphorDark;
            cb.selectedColor = RetroPalette.PhosphorDark;
            cb.pressedColor = RetroPalette.PhosphorMain;
            cb.fadeDuration = 0.06f;
            btn.colors = cb;

            labelText = CreateText("Label", go.transform, font, label, 16, RetroPalette.PhosphorBright, TextAnchor.MiddleCenter);
            StretchFull(labelText.rectTransform);
            return btn;
        }

        private static CrtSlider CreateLabeledCrtSlider(
            string name,
            Transform parent,
            Font font,
            Sprite whiteSq,
            string label,
            Vector2 anchoredPos,
            float rowWidth,
            out Text valueText)
        {
            GameObject row = CreateUiObject(name + "_Row", parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = rowRt.anchorMax = new Vector2(0.5f, 0.5f);
            rowRt.anchoredPosition = anchoredPos;
            rowRt.sizeDelta = new Vector2(rowWidth, 30f);

            Text lbl = CreateText("Label", row.transform, font, label, 16, RetroPalette.PhosphorMain, TextAnchor.MiddleLeft);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.24f, 1f);
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;

            GameObject sliderGo = CreateUiObject(name, row.transform);
            RectTransform sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.26f, 0.5f);
            sRt.anchorMax = new Vector2(0.79f, 0.5f);
            sRt.sizeDelta = new Vector2(0f, 20f);

            GameObject bgGo = CreateUiObject("Background", sliderGo.transform);
            StretchFull(bgGo.GetComponent<RectTransform>());
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = whiteSq;
            bgImg.color = RetroPalette.BgCodeDim;

            GameObject fillArea = CreateUiObject("Fill Area", sliderGo.transform);
            StretchFull(fillArea.GetComponent<RectTransform>());
            GameObject fillGo = CreateUiObject("Fill", fillArea.transform);
            StretchFull(fillGo.GetComponent<RectTransform>());
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = whiteSq;
            fillImg.color = RetroPalette.PhosphorMain;

            GameObject handleArea = CreateUiObject("Handle Slide Area", sliderGo.transform);
            StretchFull(handleArea.GetComponent<RectTransform>());
            GameObject handleGo = CreateUiObject("Handle", handleArea.transform);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(12f, 26f);
            Image hImg = handleGo.AddComponent<Image>();
            hImg.sprite = whiteSq;
            hImg.color = RetroPalette.AmberBright;

            CrtSlider slider = sliderGo.AddComponent<CrtSlider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.6f;
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;

            valueText = CreateText("ValueText", row.transform, font, "60%", 16, RetroPalette.AmberAccent, TextAnchor.MiddleRight);
            valueText.rectTransform.anchorMin = new Vector2(0.81f, 0f);
            valueText.rectTransform.anchorMax = new Vector2(1f, 1f);
            valueText.rectTransform.offsetMin = Vector2.zero;
            valueText.rectTransform.offsetMax = Vector2.zero;

            return slider;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static void SetRef(Object target, string propName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning($"[BotRush] Property '{propName}' not found on {target.GetType().Name}");
            }
        }

        private static void SetSpriteArray(Object target, string propName, Sprite[] sprites)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
