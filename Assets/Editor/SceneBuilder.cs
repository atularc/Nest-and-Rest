using System.Collections.Generic;
using TMPro;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace AnimalHomes.EditorTools
{
    /// <summary>
    /// Authors Main.unity: the whole canvas (every screen, panel, button, string slot, bead pool, FX pool)
    /// is created here in the editor and saved into the scene, with all references and button events
    /// serialized. At runtime nothing is instantiated; objects are only shown, hidden and moved.
    /// Menu: Animal Homes / Build Scene.
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        const string ArtAssetPath = "Assets/Data/GameArt.asset";
        static TMP_FontAsset font;
        static GameArt art;
        static readonly Color Walnut = new Color32(0x7A, 0x52, 0x36, 255);
        static readonly Color Ink = new Color32(0x1F, 0x4E, 0x5F, 255);
        static readonly Color CreamTxt = new Color32(0xFF, 0xF8, 0xEC, 255);

        static Sprite S(string rel) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/" + rel);
        static AudioClip A(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + ".ogg")
                                          ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + ".wav");

        // ================================================================== entry points
        [MenuItem("Animal Homes/Build Everything (art, levels, atlases, scene)")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ReimportArt();
            BuildArtAsset();
            if (!File.Exists(LevelBaker.PackPath)) LevelBaker.Bake();
            BuildAtlases();
            BuildScene();
            ProjectSetup.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] Build Everything done");
        }

        [MenuItem("Animal Homes/Reimport Art")]
        public static void ReimportArt()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate);
        }

        // ================================================================== GameArt
        public static GameArt BuildArtAsset()
        {
            Directory.CreateDirectory("Assets/Data");
            art = AssetDatabase.LoadAssetAtPath<GameArt>(ArtAssetPath);
            if (!art) { art = ScriptableObject.CreateInstance<GameArt>(); AssetDatabase.CreateAsset(art, ArtAssetPath); }
            string[] worlds = { "forest", "ocean", "space" };
            art.animals = Species.Key.Select((k, i) => S($"Animals/{worlds[i / 8]}_{k}.png")).ToArray();
            art.happy = Species.Key.Select((k, i) => S($"Animals/{worlds[i / 8]}_{k}_happy.png")).ToArray();
            art.sleepCover = worlds.Select(w => S($"Worlds/sleep_{w}.png")).ToArray();
            art.tangle = worlds.Select(w => S($"Worlds/tangle_{w}.png")).ToArray();
            art.homes = worlds.Select(w => S($"Worlds/home_{w}.png")).ToArray();
            art.racks = worlds.Select(w => S($"Worlds/rack_{w}.png")).ToArray();
            art.ropes = worlds.Select(w => S($"Worlds/rope_{w}.png")).ToArray();
            art.backgrounds = worlds.Select(w => S($"Backgrounds/bg_{w}.jpg")).ToArray();
            art.music = worlds.Select(w => A($"music_{w}")).ToArray();
            art.knot = S("UI/knot.png");
            art.wraps = worlds.Select(w => S($"Worlds/wrap_{w}.png")).ToArray();
            art.knots = worlds.Select(w => S($"Worlds/knot_{w}.png")).ToArray();
            art.coin = S("UI/coin.png");
            art.heart = S("FX/fx_heart.png"); art.sparkle = S("FX/fx_sparkle.png");
            art.leaf = S("FX/fx_leaf.png"); art.bubble = S("FX/fx_bubble.png"); art.glowDot = S("FX/glowdot.png");
            art.grab = A("grab"); art.rattle = A("rattle"); art.clack = A("clack"); art.thud = A("thud");
            art.chime = A("chime"); art.cheer = A("cheer"); art.ding = A("ding"); art.jingle = A("jingle");
            art.reveal = A("reveal"); art.tap = A("tap"); art.swingBack = A("swing"); art.homeIn = A("homein");
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            return art;
        }

        // ================================================================== atlases
        [MenuItem("Animal Homes/Build Sprite Atlases")]
        public static void BuildAtlases()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.AlwaysOnAtlas;
            MakeAtlas("Assets/Data/Atlas_Animals.spriteatlas", new[] { "Assets/Art/Animals" }, 90);
            MakeAtlas("Assets/Data/Atlas_Game.spriteatlas", new[] { "Assets/Art/Worlds", "Assets/Art/Icons", "Assets/Art/UI", "Assets/Art/FX" }, 85);
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
        }

        static void MakeAtlas(string path, string[] folders, int quality)
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if (!atlas)
            {
                atlas = new SpriteAtlas();
                AssetDatabase.CreateAsset(atlas, path);
            }
            atlas.Remove(atlas.GetPackables());
            atlas.Add(folders.Select(f => AssetDatabase.LoadAssetAtPath<Object>(f)).Where(o => o).ToArray());
            atlas.SetPackingSettings(new SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, padding = 2 });
            atlas.SetTextureSettings(new SpriteAtlasTextureSettings { generateMipMaps = false, filterMode = FilterMode.Bilinear, sRGB = true });
            atlas.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                maxTextureSize = 2048, textureCompression = TextureImporterCompression.CompressedHQ,
                crunchedCompression = true, compressionQuality = quality
            });
            EditorUtility.SetDirty(atlas);
        }

        // ================================================================== scene
        [MenuItem("Animal Homes/Build Scene")]
        public static void BuildScene()
        {
            font = EnsureFont();
            art = art ? art : BuildArtAsset();
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // camera + event system + audio
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0xF6, 0xEE, 0xDF, 255);
            camGo.transform.position = new Vector3(0, 0, -10);
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var audioGo = new GameObject("Audio");
            var audio = audioGo.AddComponent<AudioService>();
            audio.art = art;
            audio.sfx = audioGo.AddComponent<AudioSource>(); audio.sfx.playOnAwake = false;
            audio.musicSource = audioGo.AddComponent<AudioSource>();
            audio.musicSource.clip = art.music[0]; audio.musicSource.loop = true; audio.musicSource.volume = 0.45f; audio.musicSource.playOnAwake = true;

            // canvas
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var root = canvasGo.transform;

            var bg = Img("Background", root, art.backgrounds[0], Vector2.zero, Vector2.zero);
            Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fitter.aspectRatio = 540f / 960f;

            var safe = UI("Safe Area 1080x1920", root, new Vector2(1080, 1920), Vector2.zero);

            var gc = new GameObject("GameController").AddComponent<GameController>();
            gc.art = art;
            gc.levelPack = AssetDatabase.LoadAssetAtPath<TextAsset>(LevelBaker.PackPath);
            gc.background = bg;

            BuildGameScreen(safe, gc);
            BuildLoading(safe, gc);
            BuildWin(safe, gc);
            BuildStuck(safe, gc);
            BuildSettings(safe, gc);
            BuildFx(safe, gc);
            StyleGsLabels(safe);

            gc.homeScreen.SetActive(true);   // loading screen
            gc.gameScreen.SetActive(false);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[SceneBuilder] Main.unity written");
        }

        // ================================================================== game screen
        static void BuildGameScreen(RectTransform safe, GameController gc)
        {
            var screen = UI("Game Screen", safe, new Vector2(1080, 1920), Vector2.zero);
            gc.gameScreen = screen.gameObject;

            // Sort Streak proportions (doc): top bar 0-10%, goal shelf 10-21%, homes 25-30%, rack 30-32%,
            // ropes 32-74%, tools 83-90%. 1% = 19.2 px.
            // ---- top bar (0-10%)
            var top = Zone("Top Bar", screen, 0, 192);
            var settings = RoundButton("Settings Button", top, "white", Icon("c_gear") ? "c_gear" : "icon_settings", 112, new Vector2(-460, 0));
            Wire(settings, gc.UI_Settings);
            var home = RoundButton("Home Button", top, "cream", "icon_home", 112, new Vector2(-330, 0));
            home.gameObject.SetActive(false);   // doc top bar: settings (left), level (centre), coins (right)
            Wire(home, gc.UI_Home);
            var levelPill = Pill("Level Pill", top, new Color(1f, 1f, 1f, 0.82f), new Vector2(340, 88), new Vector2(0, 8));
            gc.levelText = Txt("Level Text", levelPill, "Level 1", 50, Ink, new Vector2(340, 88), Vector2.zero, FontStyle.Bold);
            var hard = Pill("Hard Tag", top, new Color32(0xFF, 0x5A, 0x5F, 255), new Vector2(150, 48), new Vector2(0, -56));
            Txt("Label", hard, "Hard", 34, CreamTxt, new Vector2(150, 52), Vector2.zero, FontStyle.Bold);
            gc.hardTag = hard.gameObject;
            var coins = CoinPill(top, new Vector2(390, 0), out gc.coinText, out gc.coinIcon);

            // ---- goal shelf (10-21%)
            var goals = Zone("Goal Area", screen, 170, 100);
            gc.goalShelf = GoalShelfUI(goals);

            // ---- play area (25-74%): homes, rack, ropes
            var play = Zone("Play Area", screen, 280, 1330);
            var board = UI("Board", play, new Vector2(1080, 1330), Vector2.zero);
            var bv = board.gameObject.AddComponent<BoardView>();
            bv.boardRect = board; bv.art = art; bv.game = gc;
            gc.boardView = bv; gc.boardRect = board;
            var rack = Img("Rack", board, art.racks[0], new Vector2(1000, 58), new Vector2(0, 344));
            rack.raycastTarget = false; rack.type = Image.Type.Sliced;   // pole ends keep their shape (BoardView sets the scale)
            bv.racks = new[] { rack.rectTransform };
            bv.strings = new StringView[10];
            for (int i = 0; i < 10; i++) bv.strings[i] = StringSlot(board, i);
            var drag = UI("Drag Layer", board, new Vector2(1080, 1330), Vector2.zero);
            bv.dragLayer = drag;
            bv.pool = new BeadView[60];
            for (int i = 0; i < 60; i++) bv.pool[i] = BeadSlot(drag, i);
            // tutorial hand (local AI art), drawn over the board; pivot = the fingertip so it presses exactly on an animal
            var hand = Img("Tutorial Hand", board, S("UI/tut_hand.png"), new Vector2(130, 130), Vector2.zero);
            hand.preserveAspect = true; hand.raycastTarget = false;
            hand.rectTransform.pivot = HandTip;
            hand.gameObject.SetActive(false);
            bv.hand = hand;

            // tutorial banner (as in other sort games): soft white rounded banner, the text on it; GameController toggles the banner
            var banner = Pill("Tutorial Banner", play, new Color(1f, 1f, 1f, 0.92f), new Vector2(900, 124), new Vector2(0, -330));
            gc.tutorialText = Txt("Tutorial Text", banner, "Drag an animal onto one of its family", 46, Walnut, new Vector2(820, 110), Vector2.zero, FontStyle.Bold);
            // user 2026-12-15: long hints ran off both screen edges. 60 px side margins, shrink to fit, up to 2 lines.
            gc.tutorialText.rectTransform.sizeDelta = new Vector2(820, 110);
            gc.tutorialText.enableAutoSizing = true; gc.tutorialText.fontSizeMin = 30; gc.tutorialText.fontSizeMax = 46;
            gc.tutorialText.textWrappingMode = TextWrappingModes.Normal; gc.tutorialText.alignment = TextAlignmentOptions.Center;
            banner.gameObject.SetActive(false);

            // ---- tool bar (83-90%): 4 square buttons, 13% wide
            var tools = Zone("Tool Bar", screen, 1630, 220);
            gc.hintTool = Tool(tools, "Hint", "hint", "icon_hint", -375, gc.UI_Hint);
            gc.undoTool = Tool(tools, "Undo", "undo", "icon_undo", -125, gc.UI_Undo);
            gc.addTool = Tool(tools, "Add Rope", "add", "icon_addrope", 125, gc.UI_AddString);
            gc.restartTool = Tool(tools, "Reset", "reset", "icon_restart", 375, gc.UI_Restart);
        }

        static readonly Vector2 HandTip = new Vector2(0.133f, 0.957f);   // fingertip in Art/UI/tut_hand.png (0..1, from bottom-left)

        static StringView StringSlot(RectTransform board, int i)
        {
            var root = UI($"String {i}", board, new Vector2(150, 700), Vector2.zero);
            root.pivot = new Vector2(0.5f, 1f);
            var sv = root.gameObject.AddComponent<StringView>();
            var glow = Img("Glow", root, S("UI/glow.png"), new Vector2(160, 700), Vector2.zero);
            glow.type = Image.Type.Sliced; glow.color = new Color(1f, 1f, 1f, 0f); glow.raycastTarget = false;   // reference: pale column on hover
            var hit = Img("Hit Area", root, null, new Vector2(170, 720), Vector2.zero);
            hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = false;
            var pivot = UI("Pivot", root, Vector2.zero, Vector2.zero);
            pivot.pivot = new Vector2(0.5f, 1f);
            var cord = Img("Cord", pivot, art.ropes[0], new Vector2(14, 600), Vector2.zero);
            cord.type = Image.Type.Tiled; cord.raycastTarget = false; cord.rectTransform.pivot = new Vector2(0.5f, 1f);
            var knot = Img("Knot", pivot, art.knot, new Vector2(50, 60), new Vector2(0, -600));
            knot.raycastTarget = false; knot.preserveAspect = true;
            var homeImg = Img("Home", root, art.homes[0], new Vector2(130, 130), new Vector2(0, 66));
            homeImg.preserveAspect = true; homeImg.raycastTarget = false;
            homeImg.rectTransform.SetSiblingIndex(0);
            var resident = Img("Resident", homeImg.rectTransform, art.happy[0], Vector2.zero, Vector2.zero);
            var rr = resident.rectTransform; rr.anchorMin = new Vector2(0.3f, 0.12f); rr.anchorMax = new Vector2(0.7f, 0.55f); rr.offsetMin = rr.offsetMax = Vector2.zero;
            resident.preserveAspect = true; resident.raycastTarget = false; resident.gameObject.SetActive(false);
            var wrap = Img("Wrap", root, art.wraps[0], new Vector2(46, 60), Vector2.zero);   // last child: coils over the rope top
            wrap.raycastTarget = false;
            sv.wrap = wrap;
            sv.home = homeImg; sv.resident = resident;
            sv.pivot = pivot; sv.cord = cord.rectTransform; sv.knot = knot.rectTransform; sv.glow = glow; sv.hitArea = hit;
            root.gameObject.SetActive(false);
            return sv;
        }

        static BeadView BeadSlot(RectTransform parent, int i)
        {
            var rt = UI($"Bead {i:00}", parent, new Vector2(110, 110), Vector2.zero);
            var bv = rt.gameObject.AddComponent<BeadView>();
            bv.rt = rt;
            var link = Img("Link", rt, art.ropes[0], new Vector2(12, 100), Vector2.zero);
            link.type = Image.Type.Tiled; link.raycastTarget = false; link.rectTransform.pivot = new Vector2(0.5f, 0f);
            var body = Img("Body", rt, art.animals[0], Vector2.zero, Vector2.zero);
            Stretch(body.rectTransform); body.raycastTarget = false; body.preserveAspect = true;
            var lockIcon = Img("Tangle", rt, art.tangle[0], Vector2.zero, Vector2.zero);
            var lr = lockIcon.rectTransform;
            lr.anchorMin = new Vector2(-0.08f, -0.08f); lr.anchorMax = new Vector2(1.08f, 1.08f); lr.offsetMin = lr.offsetMax = Vector2.zero;
            lockIcon.raycastTarget = false; lockIcon.preserveAspect = true;
            var lockText = Txt("Lock Count", rt, "1", 40, CreamTxt, Vector2.zero, Vector2.zero, FontStyle.Bold);
            var tr = lockText.rectTransform;
            tr.anchorMin = new Vector2(0.62f, -0.05f); tr.anchorMax = new Vector2(1.05f, 0.35f); tr.offsetMin = tr.offsetMax = Vector2.zero;
                        Style(lockText, new Color(0.3f, 0.2f, 0.1f, 1f), 0.2f);
            var mark = Txt("Mystery Mark", rt, "?", 64, CreamTxt, Vector2.zero, Vector2.zero, FontStyle.Bold);
            Stretch(mark.rectTransform);
                        Style(mark, new Color32(0x3E, 0x23, 0x91, 255), 0.25f);
            mark.gameObject.SetActive(false);
            bv.mysteryMark = mark.gameObject;
            bv.link = link; bv.body = body; bv.lockIcon = lockIcon; bv.lockText = lockText;
            lockIcon.gameObject.SetActive(false); lockText.gameObject.SetActive(false); link.gameObject.SetActive(false);
            rt.gameObject.SetActive(false);
            return bv;
        }

        static GoalShelf GoalShelfUI(RectTransform parent)
        {
            // compact family counter (reference layout has no big shelf): white pill, counter + mini homes
            var shelf = Img("Goal Shelf", parent, S("UI/pill.png"), new Vector2(860, 92), new Vector2(0, 0));
            shelf.type = Image.Type.Sliced; shelf.raycastTarget = false; shelf.color = new Color(1f, 1f, 1f, 0.78f);
            var gs = shelf.gameObject.AddComponent<GoalShelf>();
            var rt = shelf.rectTransform;
            gs.counter = Txt("Counter", rt, "0/5", 48, Ink, new Vector2(200, 80), new Vector2(-330, 0), FontStyle.Bold);
            gs.slots = new Image[10]; gs.faces = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                var slot = Img($"Mini Home {i}", rt, art.homes[0], new Vector2(70, 70), new Vector2(110 + (i - 4.5f) * 60, 0));
                slot.preserveAspect = true; slot.raycastTarget = false;
                var face = Img("Face", slot.rectTransform, art.happy[0], Vector2.zero, Vector2.zero);
                var fr = face.rectTransform; fr.anchorMin = new Vector2(0.28f, 0.1f); fr.anchorMax = new Vector2(0.72f, 0.56f); fr.offsetMin = fr.offsetMax = Vector2.zero;
                face.preserveAspect = true; face.raycastTarget = false; face.gameObject.SetActive(false);
                gs.slots[i] = slot; gs.faces[i] = face;
            }
            return gs;
        }

        static ToolButton Tool(RectTransform parent, string name, string colourIcon, string icon, float x, UnityAction action)
        {
            bool c = Icon("c_" + colourIcon);
            var btn = RoundButton(name + " Tool", parent, c ? "white" : "mint", c ? "c_" + colourIcon : icon, 156, new Vector2(x, 24));
            Wire(btn, action);
            var tb = btn.gameObject.AddComponent<ToolButton>();
            tb.button = btn.GetComponent<UIButton>();
            var badge = Img("Count Badge", btn.transform, S("UI/dot.png"), new Vector2(58, 58), new Vector2(58, 58));
            badge.color = new Color32(0xFF, 0x5A, 0x5F, 255); badge.raycastTarget = false;
            tb.badgeText = Txt("Count", badge.rectTransform, "1", 34, CreamTxt, new Vector2(56, 56), Vector2.zero, FontStyle.Bold);
            tb.badge = badge.gameObject;
            var ad = Img("Ad Badge", btn.transform, S("UI/dot.png"), new Vector2(60, 60), new Vector2(58, 58));
            ad.color = new Color32(0x5F, 0xD0, 0x68, 255); ad.raycastTarget = false;
            var adIcon = Img("Icon", ad.rectTransform, Icon("icon_ad"), new Vector2(38, 38), Vector2.zero);
            adIcon.color = CreamTxt; adIcon.raycastTarget = false; adIcon.preserveAspect = true;
            tb.adBadge = ad.gameObject;
            ad.gameObject.SetActive(false);
            var lbl = Txt("Label", btn.transform, name, 34, Color.white, new Vector2(240, 48), new Vector2(0, -106), FontStyle.Bold);
            lbl.enableAutoSizing = false;
            Style(lbl, Navy, 0.24f);
            return tb;
        }

        // ================================================================== design tokens (measured, 1080x1920 reference)
        // spacing: 8-pt scale only | type scale | one content column | one button height | touch >= 132 px (44 pt @3x)
        static class Sp { public const float S1 = 8, S2 = 16, S3 = 24, S4 = 32, S6 = 48, S8 = 64; }
        static class Ts { public const int Display = 120, Title = 64, Button = 52, Body = 40, Label = 36, Caption = 32; }
        const float PanelW = 896f, ColW = 768f, BtnH = 144f, HeaderClear = 192f, BottomPad = 64f;
        static float HalfBtnW => (ColW - Sp.S4) / 2f;            // 368: two buttons fill the column with a 32 gap
        static float HalfBtnX => (HalfBtnW + Sp.S4) / 2f;        // 200
        static readonly Color Navy = new Color32(0x1B, 0x3F, 0x8F, 255);
        static readonly Color StatusInk = new Color32(0x24, 0x47, 0x6B, 255);
        static float Pct(float fromTop) => 960f - fromTop * 1920f;   // screen % from top -> anchored y

        // ================================================================== loading (home screen removed 2026-12-15)
        static void BuildLoading(RectTransform safe, GameController gc)
        {
            // Approved mock-up V2-B (1080 x 1920 reference, y from the top -> anchored = 960 - y):
            // logo 720 wide, top edge at 96 (5 %) | flat island 960 wide centred at y 1010 with three happy animals 140 at its doors
            // | green bar 640 x 48 centred at y 1600 | "Loading... N%" pill 420 x 64, 32 under the bar.
            var scr = UI("Loading Screen", safe, new Vector2(1080, 1920), Vector2.zero);
            gc.homeScreen = scr.gameObject;
            var holder = UI("Fit", scr, new Vector2(1080, 1920), Vector2.zero); Stretch(holder);
            var bgS = S("Backgrounds/loading.jpg") ?? art.backgrounds[0];
            var bg = Img("Loading Background", holder, bgS, Vector2.zero, Vector2.zero); Stretch(bg.rectTransform);
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = bgS.rect.width / bgS.rect.height;
            bg.raycastTarget = true;

            var logoS = S("UI/logo_nest_rest.png");
            float logoW = 720, logoH = logoS ? logoW * logoS.rect.height / logoS.rect.width : 500;
            var logo = Img("Logo", scr, logoS, new Vector2(logoW, logoH), new Vector2(0, 960 - 96 - logoH / 2f));
            logo.preserveAspect = true; logo.raycastTarget = false;

            var islS = S("UI/loading_island.png");
            float islW = 960, islH = islS ? islW * islS.rect.height / islS.rect.width : 741, islY = 960 - 1010;
            var isl = Img("Island", scr, islS, new Vector2(islW, islH), new Vector2(0, islY));
            isl.preserveAspect = true; isl.raycastTarget = false;
            float feet = islY + islH / 2f - islH * 0.53f;               // grass line of the island art
            float[] ax = { 290 - 540, 545 - 540, 790 - 540 };
            Sprite[] who = { HappyOf("forest_fox"), HappyOf("ocean_clownfish"), HappyOf("space_green_alien") };
            gc.loadingAnimals = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var a = Img($"Animal {i}", scr, who[i] ?? art.happy[0], new Vector2(140, 140), Vector2.zero);
                a.preserveAspect = true; a.raycastTarget = false;
                var ar = a.rectTransform; ar.pivot = new Vector2(0.5f, 0f); ar.anchoredPosition = new Vector2(ax[i], feet);
                gc.loadingAnimals[i] = ar;
            }

            // Grill Sort loading bar at native size (no squashed caps): frame 660x76 (caps 38), fill 48 high (caps 24),
            // fill inset 14 on every side -> full width 632, minimum width 48 (two caps)
            const float trackW = 660, trackH = 76, fillH = 48, inset = (trackH - fillH) / 2f; const float barY = 960 - 1600;
            var track = Img("Bar Track", scr, S("UI/gsx_load_frame.png"), new Vector2(trackW, trackH), new Vector2(0, barY));
            track.type = Image.Type.Sliced; track.raycastTarget = false;
            var fill = Img("Bar Fill", track.rectTransform, S("UI/gsx_load_fill.png"), new Vector2(fillH, fillH), Vector2.zero);
            fill.type = Image.Type.Sliced; fill.raycastTarget = false;
            var fr = fill.rectTransform; fr.anchorMin = fr.anchorMax = new Vector2(0, 0.5f); fr.pivot = new Vector2(0, 0.5f); fr.anchoredPosition = new Vector2(inset, 0);
            gc.loadingFill = fr; gc.loadingRunner = null; gc.loadingHome = null; gc.loadingTip = null;

            const float pillW = 420, pillH = 64;
            var pill = Pill("Status Pill", scr, new Color(1f, 1f, 1f, 0.92f), new Vector2(pillW, pillH), new Vector2(0, barY - trackH / 2f - Sp.S4 - pillH / 2f));
            gc.loadingStatus = Txt("Status", pill, "Loading... 0%", Ts.Caption, StatusInk, new Vector2(pillW - Sp.S4, 48), Vector2.zero, FontStyle.Bold);
            gc.loadingStatus.enableAutoSizing = false;
        }

        static Sprite HappyOf(string id) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Animals/{id}_happy.png");

        // ================================================================== panels
        // Grill Sort S08 frame, recoloured: sky-blue body, royal-blue title tab, red close.
        // Vertical stack from HeaderClear under the top edge, blocks separated by tokens, last block ends BottomPad above the edge.
        static RectTransform Panel(RectTransform safe, string name, Vector2 size, out CanvasGroup group, string title) => Panel(safe, name, size, out group, title, out _);

        // Grill Sort popup frame, numbers read from GrillSort/Scenes/Game.unity (Stuck/Pause popups), panel-local before the 0.9 scale.
        static readonly Vector2 GsPanel = new Vector2(938, 1044);
        static RectTransform Panel(RectTransform safe, string name, Vector2 size, out CanvasGroup group, string title, out TMP_Text titleText)
        {
            var root = UI(name, safe, new Vector2(1080, 1920), Vector2.zero);
            group = root.gameObject.AddComponent<CanvasGroup>();
            var dim = Img("Dim", root, null, Vector2.zero, Vector2.zero);
            dim.color = new Color(0.04f, 0.06f, 0.14f, 0.80f);
            var dr = dim.rectTransform; dr.anchorMin = new Vector2(-1, -1); dr.anchorMax = new Vector2(2, 2); dr.offsetMin = dr.offsetMax = Vector2.zero;
            var card = UI("Card", root, size, new Vector2(-4, -22));
            card.localScale = Vector3.one * 0.9f;
            var face = Img("Face", card, S("UI/gs8_panel.png"), size, Vector2.zero);
            float top = size.y / 2f;   // Grill Sort offsets below the top edge (panel 1044: top 522)
            face.type = Image.Type.Sliced;
            titleText = null;
            if (title != null)
            {
                var head = Img("Header", card, S("UI/gs8_header.png"), new Vector2(598, 211), new Vector2(8.5f, top - 67.5f));
                head.raycastTarget = false;
                titleText = Txt("Title", card, title, 106, Color.white, new Vector2(561, 150), new Vector2(0.9f, top - 59.5f), FontStyle.Bold);
                titleText.enableAutoSizing = true; titleText.fontSizeMin = 70; titleText.fontSizeMax = 106;
                titleText.alignment = TextAlignmentOptions.CenterGeoAligned;
                Style(titleText, Navy, 0.22f);
            }
            root.gameObject.SetActive(false);
            return card;
        }

        static float Top(Vector2 size) => size.y / 2f;

        static Image Well(RectTransform card, Vector2 size, Vector2 pos)
        {
            var w = Img("Card Surface", card, S("UI/card_round.png"), size, pos);
            w.type = Image.Type.Sliced; w.raycastTarget = false;
            return w;
        }

        static UIButton CloseButton(RectTransform card, Vector2 size, GameController gc, UnityAction action = null)
        {
            var rt = UI("Close", card, new Vector2(150, 148), new Vector2(400, size.y / 2f - 90));   // Grill Sort: top-right, 6 px past the edge
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            rt.gameObject.AddComponent<CanvasGroup>();
            var face = Img("Face", rt, S("UI/gs8_close.png"), new Vector2(150, 148), Vector2.zero);
            face.raycastTarget = false; face.preserveAspect = true;
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = face;
            var ub = rt.gameObject.AddComponent<UIButton>(); ub.face = face.rectTransform; ub.faceImage = face; ub.lip = 4;
            Wire(b, action ?? gc.UI_ClosePanel);
            return ub;
        }

        // Grill Sort well (cream card) 766 x 396 at (1, 127)
        static Image GsWell(RectTransform card, float dy = 0)
        {
            var w = Img("Well", card, S("UI/gs8_well.png"), new Vector2(766, 396), new Vector2(1, 127 + dy));
            w.type = Image.Type.Sliced; w.raycastTarget = false;
            return w;
        }

        // Grill Sort bottom button pair centres (-196, -248) / (196, -248); rectangle faces 368 x 168, 24 apart = 760 = well width
        static readonly Vector2 GsBtn = new Vector2(368, 168);
        const float GsBtnX = 196, GsBtnY = -248;

        // text-only link button (Grill Sort "Restore Purchases" / "Undo last move" rows: 440 x 52, fs37 ink)
        static Button TextLink(RectTransform parent, string name, string text, Vector2 box, Vector2 pos, UnityAction action)
        {
            var t = Txt(name, parent, text, 37, Ink, box, pos, FontStyle.Bold);
            t.enableAutoSizing = true; t.fontSizeMin = 26; t.fontSizeMax = 37; t.alignment = TextAlignmentOptions.CenterGeoAligned;
            t.raycastTarget = true;
            var b = t.gameObject.AddComponent<Button>(); b.targetGraphic = t;
            Wire(b, action);
            return b;
        }

        static TextMeshProUGUI InkText(RectTransform parent, string name, string text, int size, Vector2 box, Vector2 pos, FontStyle st = FontStyle.Bold)
        {
            var t = Txt(name, parent, text, size, Ink, box, pos, st);
            t.enableAutoSizing = false;
            return t;
        }

        static Button LabelButton(string name, RectTransform card, string style, string label, Vector2 size, Vector2 pos)
        {
            var b = MakeButton(name, card, style, size, pos);
            var t = Txt("Label", b.GetComponent<UIButton>().face, label, Ts.Button, Color.white, new Vector2(size.x - Sp.S6, 64), new Vector2(0, Sp.S1 * 0.75f), FontStyle.Bold);
            t.enableAutoSizing = false;
            return b;
        }

        static void BuildWin(RectTransform safe, GameController gc)
        {
            // Grill Sort WinPopup: full screen, no panel/close. Centres: title 630 | row 340 | coin pile 0 | amount -150 | buttons -480.
            var root = UI("Win Panel", safe, new Vector2(1080, 1920), Vector2.zero);
            gc.winPanel = root.gameObject.AddComponent<CanvasGroup>();
            var dim = Img("Dim", root, null, Vector2.zero, Vector2.zero);
            dim.color = new Color(0.04f, 0.06f, 0.14f, 0.88f);
            var dr = dim.rectTransform; dr.anchorMin = new Vector2(-1, -1); dr.anchorMax = new Vector2(2, 2); dr.offsetMin = dr.offsetMax = Vector2.zero;
            // confetti behind the content (never covers title/buttons), white rects tinted at runtime
            var conf = UI("Confetti", root, new Vector2(1080, 1920), Vector2.zero);
            var confetti = new Image[36];
            for (int i = 0; i < confetti.Length; i++) { confetti[i] = Img($"Piece {i}", conf, null, new Vector2(18, 30), Vector2.zero); confetti[i].raycastTarget = false; }
            var c = UI("Content", root, new Vector2(1080, 1920), Vector2.zero);

            gc.winTitle = Txt("Title", c, "Level\nComplete!", 140, Color.white, new Vector2(1060, 330), new Vector2(0, 630), FontStyle.Bold);
            gc.winTitle.enableAutoSizing = false; gc.winTitle.lineSpacing = -14; gc.winTitle.textWrappingMode = TextWrappingModes.NoWrap;
            gc.winTitle.enableVertexGradient = true;
            gc.winTitle.colorGradient = new VertexGradient(new Color32(255, 240, 110, 255), new Color32(255, 240, 110, 255), new Color32(255, 150, 30, 255), new Color32(255, 150, 30, 255));
            Style(gc.winTitle, new Color32(0x6B, 0x3A, 0x12, 255), 0.22f);

            // families that went home: centred row (inactive ones collapse), 104 each, 12 apart -> 8 = 916 wide, 82 clear each side
            var row = UI("Families", c, new Vector2(1080, 150), new Vector2(0, 340));
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            gc.winSets = new Image[8];
            for (int i = 0; i < 8; i++)
            {
                var b = Img($"Family {i}", row, art.happy[i], new Vector2(104, 104), Vector2.zero);
                b.preserveAspect = true; b.raycastTarget = false;
                gc.winSets[i] = b;
            }
            gc.winChapter = Txt("New Friend", c, "New friend", 40, Color.white, new Vector2(900, 96), new Vector2(0, 216), FontStyle.Bold);
            gc.winChapter.enableAutoSizing = true; gc.winChapter.fontSizeMin = 28; gc.winChapter.fontSizeMax = 40;
            gc.winChapter.textWrappingMode = TextWrappingModes.Normal;

            // coin pile (Grill Sort "Bubble" 520 x 360 at 0,0: glow + coins)
            // Grill Sort bubble: rays 820 x 820 col(1, .86, .42, .35) + glow 640 x 460, then the coins; sparkles twinkle around them
            var rays = Img("Rays", c, S("UI/gsx_rays.png"), new Vector2(820, 820), Vector2.zero);
            rays.color = new Color(1f, 0.86f, 0.42f, 0.35f); rays.raycastTarget = false;
            var glow = Img("Glow", c, S("UI/gsx_glow.png"), new Vector2(640, 460), Vector2.zero);
            glow.color = new Color(1f, 0.9f, 0.55f, 0.85f); glow.raycastTarget = false;
            var sparkles = new Image[8];
            for (int i = 0; i < sparkles.Length; i++) { sparkles[i] = Img($"Sparkle {i}", c, art.sparkle, new Vector2(56, 56), Vector2.zero); sparkles[i].preserveAspect = true; sparkles[i].raycastTarget = false; }
            var wfx = root.gameObject.AddComponent<WinFx>();
            wfx.rays = rays.rectTransform; wfx.glow = glow.rectTransform; wfx.sparkles = sparkles; wfx.confetti = confetti; wfx.area = conf;
            // one crisp flat coin pile (512 source, shown at 300 x 279): bottom -100 sits 8 above the amount text (-105), top 179 below the chapter line
            var pile = Img("Coin Pile", c, S("UI/coin_pile.png"), new Vector2(300, 279), Vector2.zero);   // Grill Sort bubble centre (0,0); amounts now live on the claim buttons pile.preserveAspect = true; pile.raycastTarget = false;

            // Grill Sort WinPopup ClaimButton (GrillSortSetup.ClaimButton + Docs/Mockups/V2-WinScreen.png): V2 green | orange,
            // 420 x 160 at (-240, -480) / (240, -480). Title row at y +27 (h 46, font 36) | coin 60 + amount (font 58, gap 12) at y -20.
            // Orange gets the blue video tag (92 wide) on its top-left corner at (-180, 74).
            var winBtn = new Vector2(420, 160);
            var next = GsPill("Claim", c, true, new Vector2(-240, -480), "UI/gsx_win_green.png", winBtn);
            gc.winCoins = ClaimRows(next, true, "Completed");
            Wire(next, gc.UI_Next);
            var dbl = GsPill("ClaimX", c, false, new Vector2(240, -480), "UI/gsx_win_orange.png", winBtn);
            gc.winDoubleAmount = ClaimRows(dbl, false, "Claim");
            var vt = Img("VideoTag", dbl.GetComponent<UIButton>().face, S("UI/gsx_video_tag.png"), new Vector2(92, 92), new Vector2(-180, 74));
            vt.preserveAspect = true; vt.raycastTarget = false;
            Wire(dbl, gc.UI_DoubleCoins);
            gc.doubleButton = dbl.GetComponent<UIButton>();
            root.gameObject.SetActive(false);
        }

        // Grill Sort video/AD tag: 92 x 76 on the top-left corner, overhanging the top edge by 32
        static GameObject VideoTag(RectTransform face, Vector2 pos)
        {
            var tag = Img("Ad Tag", face, S("UI/pill.png"), new Vector2(92, 60), pos);
            tag.type = Image.Type.Sliced; tag.color = new Color32(0xD6, 0x29, 0x29, 255); tag.raycastTarget = false;
            var t = Txt("AD", tag.rectTransform, "AD", 30, Color.white, new Vector2(92, 48), Vector2.zero, FontStyle.Bold);
            t.enableAutoSizing = false;
            return tag.gameObject;
        }

        static void BuildStuck(RectTransform safe, GameController gc)
        {
            // Grill Sort StuckPopup "Offer" page: well with tile + icon + caption, coin/ad button pair, reason + undo links, close = give up.
            var card = Panel(safe, "Stuck Panel", GsPanel, out gc.stuckPanel, "So close!");
            CloseButton(card, GsPanel, gc, gc.UI_StuckRestart);
            GsWell(card);
            var tile = Img("Tile", card, S("UI/card_round.png"), new Vector2(208, 208), new Vector2(0, 173));
            tile.type = Image.Type.Sliced; tile.color = new Color32(0xD6, 0xBA, 0x8C, 255); tile.raycastTarget = false;
            IconImg(card, Icon("c_add") ? "c_add" : "w_icon_addrope", 150, new Vector2(0, 177), Color.white);
            var x1 = Txt("x1", card, "x1", 50, Color.white, new Vector2(100, 64), new Vector2(118, 97), FontStyle.Bold);
            x1.enableAutoSizing = false; Style(x1, new Color32(0x6B, 0x3A, 0x12, 255), 0.22f);
            var cap = Txt("Caption", card, "Add 1 rope and continue", 50, Ink, new Vector2(696, 64), new Vector2(0, 24.1f), FontStyle.Bold);
            cap.enableAutoSizing = true; cap.fontSizeMin = 37.5f; cap.fontSizeMax = 50; cap.alignment = TextAlignmentOptions.CenterGeoAligned;

            // Grill Sort "Buy" (green): icon 74 at (-60.5, 7) + label at (41.5, 7); "Free" (orange): AD tag at (-70, 13) + label at (49, 13)
            var add = GsPill("Add String", card, true, new Vector2(-198.5f, -245f));
            Wire(add, gc.UI_StuckAdd);
            IconImg(add.GetComponent<UIButton>().face, IconOr("w_icon_addrope", "c_add"), 74, new Vector2(-60.5f, 7), Color.white);
            PillLabel(add, true, "Add", new Vector2(41.5f, 7), new Vector2(150, 90));
            gc.stuckAdd = add.GetComponent<UIButton>();
            gc.stuckAddAd = PillAdTag(add, new Vector2(-150, 70));
            var undo = GsPill("Undo", card, false, new Vector2(192.5f, -251f));
            Wire(undo, gc.UI_StuckUndo);
            gc.stuckUndoAd = PillAdTag(undo, new Vector2(-70, 13));
            PillLabel(undo, false, "Undo", new Vector2(49, 13), new Vector2(160, 90));
            gc.stuckUndo = undo.GetComponent<UIButton>();

            InkText(card, "Reason", "No moves left on the ropes.", 37, new Vector2(700, 52), new Vector2(0, -390.5f), FontStyle.Normal);
            TextLink(card, "Restart Link", "Restart level", new Vector2(420, 52), new Vector2(0, -452.5f), gc.UI_StuckRestart);
        }

        // Grill Sort S08 pill buttons, original art: green 397 x 219, orange 395 x 206 (sizes as in GrillSort Game.unity).
        static readonly Vector2 PillGreen = new Vector2(397, 219), PillOrange = new Vector2(395, 206);
        static readonly Color GsGreenInk = new Color32(0x1E, 0x6B, 0x12, 255), GsBrownInk = new Color32(0x8A, 0x45, 0x0A, 255);
        static Button GsPill(string name, RectTransform parent, bool green, Vector2 pos, string sprite = null, Vector2? sizeOverride = null)
        {
            var size = sizeOverride ?? (green ? PillGreen : PillOrange);
            var rt = UI(name, parent, size, pos);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            rt.gameObject.AddComponent<CanvasGroup>();
            var face = Img("Face", rt, S(sprite ?? (green ? "UI/gsx_pill_green.png" : "UI/gsx_pill_orange.png")), size, Vector2.zero);
            face.raycastTarget = false; if (sprite != null) face.type = Image.Type.Sliced;
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = face; b.transition = Selectable.Transition.ColorTint;
            var cb = b.colors; cb.pressedColor = new Color(0.92f, 0.92f, 0.92f); cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f); b.colors = cb;
            var ub = rt.gameObject.AddComponent<UIButton>();
            ub.face = face.rectTransform; ub.faceImage = face; ub.lipImage = null; ub.lip = 5;
            return b;
        }

        // label as Grill Sort: white, outline in the pill's dark hue, auto 44.45-63.5
        static TMP_Text ClaimRows(Button b, bool green, string title)
        {
            var face = (RectTransform)b.GetComponent<UIButton>().face;
            var t = Txt("Title", face, title, 36, Color.white, new Vector2(380, 46), new Vector2(0, 27), FontStyle.Bold);
            t.enableAutoSizing = false; t.alignment = TextAlignmentOptions.CenterGeoAligned; t.textWrappingMode = TextWrappingModes.NoWrap;
            Style(t, green ? GsGreenInk : GsBrownInk, 0.22f);
            var row = CenterRow(face, "AmountRow", new Vector2(380, 60), new Vector2(0, -20), 12);
            var coin = Img("Coin", row, art.coin, new Vector2(60, 60), Vector2.zero); coin.preserveAspect = true; coin.raycastTarget = false;
            var le = coin.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = 60; le.preferredHeight = 60;
            var amt = Txt("Amount", row, "40", 58, Color.white, new Vector2(10, 60), Vector2.zero, FontStyle.Bold);
            amt.enableAutoSizing = false; amt.alignment = TextAlignmentOptions.CenterGeoAligned; amt.textWrappingMode = TextWrappingModes.NoWrap;
            Style(amt, green ? GsGreenInk : GsBrownInk, 0.22f);
            return amt;
        }

        static TMP_Text PillLabel(Button b, bool green, string text, Vector2 pos, Vector2 box)
        {
            var t = Txt("Label", b.GetComponent<UIButton>().face, text, 63, Color.white, box, pos, FontStyle.Bold);
            t.enableAutoSizing = true; t.fontSizeMin = 44.45f; t.fontSizeMax = 63.5f; t.alignment = TextAlignmentOptions.CenterGeoAligned;
            Style(t, green ? GsGreenInk : GsBrownInk, 0.22f);
            return t;
        }

        // Grill Sort "AD" tag inside the orange pill: red rounded 84 x 48 at (-70, 13), label at (49, 13)
        static GameObject PillAdTag(Button b, Vector2 pos)
        {
            var tag = Img("Ad Tag", b.GetComponent<UIButton>().face, S("UI/card_round.png"), new Vector2(84, 48), pos);
            tag.type = Image.Type.Sliced; tag.pixelsPerUnitMultiplier = 3f; tag.color = new Color(0.84f, 0.16f, 0.16f); tag.raycastTarget = false;
            var t = Txt("AD", tag.rectTransform, "AD", 30, Color.white, new Vector2(84, 48), Vector2.zero, FontStyle.Bold);
            t.enableAutoSizing = false; t.alignment = TextAlignmentOptions.CenterGeoAligned;
            return tag.gameObject;
        }

        static string IconOr(string a, string b) => Icon(a) ? a : b;

        // Icon + label (or label + icon) laid out by Unity at runtime, so the pair is measured from the real text width and centred.
        static RectTransform CenterRow(RectTransform parent, string name, Vector2 box, Vector2 pos, float gap)
        {
            var row = UI(name, parent, box, pos);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = gap; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            return row;
        }

        static void Fixed(Component c, float w, float h)
        {
            var le = c.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = w; le.preferredHeight = le.minHeight = h;
        }

        // Grill Sort pill content: icon left of the label, 16 apart, lifted 7 px, the pair centred on the face
        static void PairContent(Button b, string icon, string label)
        {
            var face = b.GetComponent<UIButton>().face;
            var row = CenterRow(face, "Content", new Vector2(face.sizeDelta.x - 24, 90), new Vector2(0, 7), 16);
            var ic = IconImg(row, icon, 80, Vector2.zero, Color.white); Fixed(ic, 80, 80);
            var t = Txt("Label", row, label, 56, Color.white, new Vector2(200, 90), Vector2.zero, FontStyle.Bold);
            t.enableAutoSizing = false; t.alignment = TextAlignmentOptions.CenterGeoAligned; t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void BuildSettings(RectTransform safe, GameController gc)
        {
            // Grill Sort PausePopup grid, panel 96 taller (1140) so the footer clears the thick bottom rim: everything above keeps its
            // distance from the top edge (dy = +48), then below the buttons (visible bottom -303):
            // 32 | Relaxed row 64 (centre -367) | 24 | link pair 46 (centre -446, bottom -469) | 101 to the panel edge (-570, rim inside).
            var size = new Vector2(GsPanel.x, GsPanel.y + 96); const float dy = 48;
            var card = Panel(safe, "Settings Panel", size, out gc.settingsPanel, "Settings");
            CloseButton(card, size, gc);
            var well = GsWell(card, dy).rectTransform;
            gc.soundRow = Tile(well, "Sound", "sound", -240.5f, gc.UI_ToggleSound);
            gc.musicRow = Tile(well, "Music", "music", 0, gc.UI_ToggleMusic);
            gc.vibrationRow = Tile(well, "Vibration", "vibrate", 240.5f, gc.UI_ToggleVibration);

            var restart = GsPill("Restart", card, true, new Vector2(-198.5f, -245.5f + dy));
            PillLabel(restart, true, "Restart", new Vector2(-0.5f, 7.3f), new Vector2(337, 90));
            Wire(restart, gc.UI_SettingsRestart);
            var cont = GsPill("Continue", card, false, new Vector2(192.5f, -251f + dy));
            PillLabel(cont, false, "Continue", new Vector2(5.7f, 12.8f), new Vector2(335, 90));
            Wire(cont, gc.UI_ClosePanel);

            gc.relaxedRow = RelaxedLink(card, new Vector2(0, -367), gc.UI_ToggleRelaxed);
            var links = CenterRow(card, "Links", new Vector2(700, 46), new Vector2(0, -446), 56);
            var r = TextLink(links, "Restore Purchases", "Restore Purchases", new Vector2(300, 46), Vector2.zero, gc.UI_Restore);
            var pv = TextLink(links, "Privacy", "Privacy Policy", new Vector2(300, 46), Vector2.zero, gc.UI_Privacy);
            foreach (var b in new[] { r, pv }) { var t = b.GetComponent<TMP_Text>(); t.enableAutoSizing = false; t.fontSize = 32; t.textWrappingMode = TextWrappingModes.NoWrap; t.color = new Color32(0x24, 0x47, 0x6B, 255); }
        }

        static ToggleRow Tile(RectTransform well, string label, string glyph, float x, UnityAction action)
        {
            var on = S($"UI/gs8_tile_{glyph}.png");
            var img = Img(label + " Tile", well, on, new Vector2(205, 208), new Vector2(x, 46));
            img.preserveAspect = true;
            var btn = img.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            Wire(btn, action);
            var tr = img.gameObject.AddComponent<ToggleRow>(); tr.button = btn; tr.pill = img; tr.knob = null;
            tr.onSprite = on; tr.offSprite = S($"UI/gs8_tile_{glyph}_off.png");
            tr.state = Txt("State", img.rectTransform, "", 1, new Color(0, 0, 0, 0), new Vector2(8, 8), Vector2.zero);
            // one fixed size for all three (42): widest label "Vibration" ~193 px -> right edge 337, inside the well's straight edge (383 - 32 corner inset = 351)
            var t = InkText(well, label + " Label", label, 42, new Vector2(220, 60), new Vector2(x, -102.9f));
            t.enableAutoSizing = false; t.alignment = TextAlignmentOptions.CenterGeoAligned; t.textWrappingMode = TextWrappingModes.NoWrap;
            return tr;
        }

        // "Relaxed mode" + small switch, centred together on the Grill Sort link row (440 x 64)
        static ToggleRow RelaxedLink(RectTransform card, Vector2 pos, UnityAction action)
        {
            var row = CenterRow(card, "Relaxed mode Row", new Vector2(440, 64), pos, 16);
            var hit = row.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            var btn = row.gameObject.AddComponent<Button>(); btn.targetGraphic = hit;
            Wire(btn, action);
            var tr = row.gameObject.AddComponent<ToggleRow>(); tr.button = btn;
            var t = InkText(row, "Label", "Relaxed mode", 37, new Vector2(320, 52), Vector2.zero);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var pill = Img("Pill", row, S("UI/gs8_toggle_on.png"), new Vector2(64, 64), Vector2.zero);
            pill.raycastTarget = false; pill.preserveAspect = true; Fixed(pill, 64, 64);
            tr.pill = pill; tr.knob = null; tr.onSprite = S("UI/gs8_toggle_on.png"); tr.offSprite = S("UI/gs8_toggle_off.png");
            tr.state = Txt("State", pill.rectTransform, "", 1, new Color(0, 0, 0, 0), new Vector2(8, 8), Vector2.zero);
            return tr;
        }

        // full-column row: 32 inset, label left, 104 switch right
        static ToggleRow Toggle(RectTransform card, string label, float y, float h, UnityAction action)
        {
            var row = UI(label + " Row", card, new Vector2(ColW, h), new Vector2(0, y));
            var bgImg = Img("Background", row, S("UI/card_round.png"), new Vector2(ColW, h), Vector2.zero);
            bgImg.type = Image.Type.Sliced;
            var btn = row.gameObject.AddComponent<Button>(); btn.targetGraphic = bgImg;
            Wire(btn, action);
            var tr = row.gameObject.AddComponent<ToggleRow>(); tr.button = btn;
            const float sw = 104, lw = 480;
            var t = InkText(row, "Label", label, Ts.Body, new Vector2(lw, 56), new Vector2(-ColW / 2f + Sp.S4 + lw / 2f, 0));
            t.alignment = TextAlignmentOptions.MidlineLeft;
            var pill = Img("Pill", row, S("UI/gs8_toggle_on.png"), new Vector2(sw, sw), new Vector2(ColW / 2f - Sp.S4 - sw / 2f, 0));
            pill.raycastTarget = false;
            tr.pill = pill; tr.knob = null;
            tr.onSprite = S("UI/gs8_toggle_on.png"); tr.offSprite = S("UI/gs8_toggle_off.png");
            tr.state = Txt("State", pill.rectTransform, "", 1, new Color(0, 0, 0, 0), new Vector2(8, 8), Vector2.zero);
            return tr;
        }

        // ================================================================== fx
        static void BuildFx(RectTransform safe, GameController gc)
        {
            var layer = UI("FX Layer", safe, new Vector2(1080, 1920), Vector2.zero);
            var fx = layer.gameObject.AddComponent<FxLayer>();
            fx.rect = layer; fx.art = art;
            fx.flyers = Pool(layer, "Flying Home", 6, art.homes[0], new Vector2(140, 140));
            foreach (var f in fx.flyers)
            {
                var face = Img("Face", f.rectTransform, art.happy[0], Vector2.zero, Vector2.zero);
                var fr = face.rectTransform; fr.anchorMin = new Vector2(0.3f, 0.12f); fr.anchorMax = new Vector2(0.7f, 0.55f); fr.offsetMin = fr.offsetMax = Vector2.zero;
                face.preserveAspect = true; face.raycastTarget = false; face.gameObject.SetActive(false);
            }
            fx.coins = Pool(layer, "Coin", 14, art.coin, new Vector2(56, 56));
            fx.sparkles = Pool(layer, "Sparkle", 12, art.sparkle, new Vector2(60, 60));
            fx.confetti = Pool(layer, "Confetti", 40, art.heart, new Vector2(40, 40));
            gc.fx = fx;
        }

        static Image[] Pool(RectTransform parent, string name, int n, Sprite s, Vector2 size)
        {
            var group = UI(name + "s", parent, new Vector2(1080, 1920), Vector2.zero);
            var arr = new Image[n];
            for (int i = 0; i < n; i++)
            {
                var im = Img($"{name} {i}", group, s, size, Vector2.zero);
                im.raycastTarget = false; im.preserveAspect = true;
                im.gameObject.SetActive(false);
                arr[i] = im;
            }
            return arr;
        }

        // ================================================================== widgets
        static RectTransform Zone(string name, RectTransform screen, float fromTop, float height)
        {
            var rt = UI(name, screen, new Vector2(1080, height), new Vector2(0, 960 - fromTop - height / 2));
            return rt;
        }

        static RectTransform CoinPill(RectTransform parent, Vector2 pos, out TMP_Text text, out RectTransform icon)
        {
            var pill = Pill("Coin Counter", parent, new Color(1f, 1f, 1f, 0.82f), new Vector2(240, 84), pos);
            var ci = Img("Coin Icon", pill, art.coin, new Vector2(80, 80), new Vector2(-90, 0));
            ci.preserveAspect = true; ci.raycastTarget = false;
            icon = ci.rectTransform;
            text = Txt("Amount", pill, "0", 46, Ink, new Vector2(150, 70), new Vector2(26, 0), FontStyle.Bold);
            return pill;
        }

        static RectTransform Pill(string name, RectTransform parent, Color c, Vector2 size, Vector2 pos)
        {
            var im = Img(name, parent, S("UI/pill.png"), size, pos);
            im.type = Image.Type.Sliced; im.color = c; im.raycastTarget = false;
            return im.rectTransform;
        }

        // Grill Sort button art (recoloured): one sprite with its own lip, gloss and outline
        static readonly Dictionary<string, string> GsStyle = new Dictionary<string, string> {
            { "coral", "green" }, { "amber", "gold" }, { "green", "green" }, { "cream", "blue" }, { "oak", "blue" }, { "red", "red" }, { "gold", "gold" } };
        static readonly Dictionary<string, Color> GsDeep = new Dictionary<string, Color> {
            { "orange", new Color32(0x9A, 0x4A, 0x00, 255) }, { "green", new Color32(0x1E, 0x7D, 0x45, 255) }, { "purple", new Color32(0x3E, 0x23, 0x91, 255) },
            { "red", new Color32(0xA8, 0x26, 0x26, 255) }, { "blue", new Color32(0x1D, 0x4B, 0xA6, 255) }, { "gold", new Color32(0xB9, 0x7A, 0x00, 255) } };
        static readonly Color GsTitleInk = new Color32(0x3A, 0x1E, 0x0A, 255);

        static Button MakeButton(string name, RectTransform parent, string style, Vector2 size, Vector2 pos)
        {
            var rt = UI(name, parent, size, pos);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);   // hit area >= 120x120
            rt.gameObject.AddComponent<CanvasGroup>();
            string gs = GsStyle.TryGetValue(style, out var g) ? g : "purple";
            // rounded-rectangle buttons (user 2026-12-15: proper rectangles, not capsules)
            var face = Img("Face", rt, S($"UI/btn_rect_{gs}.png"), size, Vector2.zero);
            face.type = Image.Type.Sliced; face.raycastTarget = false;
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = face; b.transition = Selectable.Transition.ColorTint;
            var cb = b.colors; cb.pressedColor = new Color(0.92f, 0.92f, 0.92f); cb.disabledColor = new Color(0.8f, 0.8f, 0.8f, 1f); b.colors = cb;
            var ub = rt.gameObject.AddComponent<UIButton>();
            ub.face = face.rectTransform; ub.faceImage = face; ub.lipImage = null; ub.lip = 5;
            rt.gameObject.AddComponent<GsLabel>().deep = GsDeep[gs];   // marks labels to restyle after content is added
            return b;
        }

        // white label with a thick outline in the button's dark hue (Grill Sort label style)
        static void StyleGsLabels(Transform root)
        {
            foreach (var m in root.GetComponentsInChildren<GsLabel>(true))
            {
                foreach (var t in m.GetComponentsInChildren<TMP_Text>(true))
                {
                    t.color = Color.white;
                    Style(t, m.deep, 0.22f);   // Grill Sort S08 button label: dark rim of the button's own hue + hard drop
                }
                Object.DestroyImmediate(m);
            }
        }

        // Readable on every world background: soft cream halo around walnut text

        static Button SquareButton(string name, RectTransform parent, string style, string icon, float d, Vector2 pos)
        {
            var rt = UI(name, parent, new Vector2(d, d), pos);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            rt.gameObject.AddComponent<CanvasGroup>();
            var lip = Img("Lip", rt, S($"UI/btn_lip_{style}.png"), new Vector2(d, d), new Vector2(0, -8));
            lip.type = Image.Type.Sliced; lip.raycastTarget = false;
            var face = Img("Face", rt, S($"UI/btn_face_{style}.png"), new Vector2(d, d), Vector2.zero);
            face.type = Image.Type.Sliced; face.raycastTarget = false;
            IconImg(face.rectTransform, icon, d * 0.6f, Vector2.zero, Walnut);
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = face;
            var cb = b.colors; cb.pressedColor = new Color(0.95f, 0.93f, 0.9f); b.colors = cb;
            var ub = rt.gameObject.AddComponent<UIButton>();
            ub.face = face.rectTransform; ub.faceImage = face; ub.lipImage = lip; ub.lip = 8;
            return b;
        }

        static Button RoundButton(string name, RectTransform parent, string style, string icon, float d, Vector2 pos)
        {
            var size = new Vector2(Mathf.Max(d, 132), Mathf.Max(d, 132));   // touch >= 132 px (44 pt)
            var rt = UI(name, parent, size, pos);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            rt.gameObject.AddComponent<CanvasGroup>();
            var lip = Img("Lip", rt, S($"UI/round_lip_{style}.png"), new Vector2(d, d), new Vector2(0, -7));
            lip.raycastTarget = false;
            var face = Img("Face", rt, S($"UI/round_face_{style}.png"), new Vector2(d, d), Vector2.zero);
            face.raycastTarget = false;
            if (icon.StartsWith("c_")) IconImg(face.rectTransform, icon, d * 0.64f, new Vector2(0, 2), Color.white);
            else if (style == "mint" && Icon("w_" + icon)) IconImg(face.rectTransform, "w_" + icon, d * 0.58f, new Vector2(0, 2), Color.white);
            else IconImg(face.rectTransform, icon, d * 0.56f, Vector2.zero, Walnut);
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = face;
            var cb = b.colors; cb.pressedColor = new Color(0.95f, 0.93f, 0.9f); b.colors = cb;
            var ub = rt.gameObject.AddComponent<UIButton>();
            ub.face = face.rectTransform; ub.faceImage = face; ub.lipImage = lip; ub.lip = 7;
            return b;
        }

        static Sprite Icon(string name) => S($"Icons/{name}.png");

        static Image IconImg(RectTransform parent, string icon, float size, Vector2 pos, Color c)
        {
            bool light = c.r > 0.85f && c.g > 0.85f && c.b > 0.8f;
            if (light && !icon.StartsWith("w_") && Icon("w_" + icon)) { icon = "w_" + icon; c = Color.white; }
            else if (light && Icon("f_" + icon)) { icon = "f_" + icon; c = Color.white; }   // flat white glyph
            var im = Img("Icon", parent, Icon(icon), new Vector2(size, size), pos);
            im.preserveAspect = true; im.raycastTarget = false;
            // icons are walnut glyphs; tint toward the wanted colour (white => keep walnut)
            im.color = c;
            return im;
        }


        static void Wire(UnityEngine.UI.Button b, UnityAction action) => UnityEventTools.AddPersistentListener(b.onClick, action);

        static RectTransform UI(string name, Transform parent, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size; rt.anchoredPosition = pos;
            go.layer = 5;
            return rt;
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Image Img(string name, Transform parent, Sprite s, Vector2 size, Vector2 pos)
        {
            var rt = UI(name, parent, size, pos);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = s;
            if (!s) im.color = new Color(1, 1, 1, 0);
            return im;
        }

        static TextMeshProUGUI Txt(string name, Transform parent, string text, int size, Color c, Vector2 box, Vector2 pos, FontStyle style = FontStyle.Normal)
        {
            var rt = UI(name, parent, box, pos);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSharedMaterial = PlainMat; t.text = text; t.color = c;
            t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(10, size * 0.55f);
            t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            t.textWrappingMode = text.Contains("\n") || box.y > size * 2.2f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        // ------------------------------------------------------------------ TMP (Grill Sort lettering: M PLUS Rounded 1c Black, OFL)
        const string FontDir = "Assets/Fonts/";
        static Material PlainMat;
        static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        public static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) { Debug.Log("[TMP] essentials present"); return; }
            var pkg = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories);
            if (pkg.Length == 0) { Debug.LogError("[TMP] essentials package not found"); return; }
            AssetDatabase.ImportPackage(pkg[0], false);
            Debug.Log("[TMP] essentials imported from " + pkg[0]);
        }

        static TMP_FontAsset EnsureFont()
        {
            string fa = FontDir + "MPLUSRounded1c-Black SDF.asset";
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fa);
            if (f == null)
            {
                var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "MPLUSRounded1c-Black.ttf");
                f = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                f.name = "MPLUSRounded1c-Black SDF";
                AssetDatabase.CreateAsset(f, fa);
                f.atlasTextures[0].name = "MPLUSRounded1c-Black SDF Atlas";
                AssetDatabase.AddObjectToAsset(f.atlasTextures[0], f);
                f.material.name = "MPLUSRounded1c-Black SDF Material";
                AssetDatabase.AddObjectToAsset(f.material, f);
            }
            f.TryAddCharacters(" ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?'\"/+-x()&%#@*");
            EditorUtility.SetDirty(f);
            font = f; PlainMat = f.material; MatCache.Clear();
            return f;
        }

        /// <summary>Outline + hard drop shadow in one colour (Grill Sort FontMat + S08Mat). width in SDF units.</summary>
        static void Style(TMP_Text t, Color outline, float width, float drop = 0.45f)
        {
            string key = $"{ColorUtility.ToHtmlStringRGB(outline)}_{width:0.00}";
            if (!MatCache.TryGetValue(key, out var m))
            {
                string path = FontDir + "Text " + key + ".mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(font.material) { name = "Text " + key }; AssetDatabase.CreateAsset(m, path); }
                m.shader = font.material.shader;
                m.SetTexture("_MainTex", font.atlasTextures[0]);
                m.EnableKeyword("OUTLINE_ON");
                m.SetColor("_OutlineColor", outline);
                m.SetFloat("_OutlineWidth", width);
                m.SetFloat("_FaceDilate", width * 0.5f);
                m.DisableKeyword("UNDERLAY_ON");                 // user 2026-12-15: clean text, no shadows
                m.SetFloat("_UnderlayOffsetY", 0f); m.SetFloat("_UnderlayDilate", 0f);
                EditorUtility.SetDirty(m);
                MatCache[key] = m;
            }
            t.fontSharedMaterial = m;
        }
    }
}
