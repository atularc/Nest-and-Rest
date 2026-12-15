using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>
    /// Runs the game: levels, tools, goal shelf, meta screens. Every UI object it touches is authored in
    /// Main.unity by the SceneBuilder and wired here through serialized fields and persistent button events.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public static bool ReducedMotion;

        [Header("Core")]
        public GameArt art;
        public BoardView boardView;
        public FxLayer fx;
        public TextAsset levelPack;
        public Image background;
        public RectTransform boardRect;

        [Header("Screens")]
        public GameObject homeScreen;      // loading screen (home screen removed 2026-12-15)
        public RectTransform loadingFill;
        public RectTransform[] loadingAnimals;
        public RectTransform loadingRunner, loadingHome;
        public TMP_Text loadingStatus, loadingTip;
        static readonly string[] Tips = { "Tip: only one family can share a rope", "Tip: fill a rope with one family to send them home", "Tip: every world has new homes to fill" };
        public GameObject gameScreen;
        public CanvasGroup winPanel, stuckPanel, albumPanel, settingsPanel, dailyPanel;

        [Header("Top bar")]
        public TMP_Text levelText;
        public GameObject hardTag;
        public TMP_Text coinText;
        public RectTransform coinIcon;

        [Header("Goal area")]
        public GoalShelf goalShelf;
        public TMP_Text tutorialText;

        [Header("Tools")]
        public ToolButton undoTool, hintTool, addTool, restartTool;

        [Header("Home")]
        public TMP_Text playLabel;
        public TMP_Text dailyLabel;
        public Image homeSet;           // a happy animal from the current world
        public TMP_Text homeCoinText;

        [Header("Win")]
        public TMP_Text winTitle;
        public Image[] winSets = new Image[8];   // families that went home, waving
        public TMP_Text winCoins, winDoubleAmount;   // Grill Sort claim buttons: base amount | doubled amount
        public TMP_Text winChapter;
        public UIButton doubleButton;

        [Header("Stuck")]
        public UIButton stuckUndo, stuckAdd;
        public GameObject stuckUndoAd, stuckAddAd;

        [Header("Album")]
        public AlbumCell[] albumCells = new AlbumCell[24];
        public TMP_Text albumTotal;
        public TMP_Text albumFact;

        [Header("Settings")]
        public ToggleRow soundRow, musicRow, vibrationRow, relaxedRow;

        [Header("Daily")]
        public DayCell[] dayCells = new DayCell[7];
        public TMP_Text dailyStreak;
        public UIButton dailyPlay;
        public TMP_Text dailyPlayLabel;

        // ---- state
        LevelPack pack;
        LevelData level;
        Board board;
        readonly List<Board> undoStack = new List<Board>();
        int freeUndo;
        bool addUsed, usedUndo, isDaily, won;
        int levelCoins;
        readonly List<int> homeThisLevel = new List<int>();
        int newSpecies = -1;
        readonly Solver solver = new Solver();
        CanvasGroup openPanel;

        SaveData Data => SaveService.Data;
        public bool InputEnabled => gameScreen.activeSelf && openPanel == null && !won && !YouTubePlayables.InputBlocked;

        // ================================================================== lifecycle
        void Awake()
        {
            YouTubePlayables.Init();
            YouTubePlayables.PauseRequested += OnPlayablesPause;
            Application.targetFrameRate = 60;
            ReducedMotion = Haptics.ReducedMotion();
            pack = levelPack ? JsonUtility.FromJson<LevelPack>(levelPack.text) : new LevelPack();
        }

        void Start()
        {
            foreach (var p in new[] { winPanel, stuckPanel, albumPanel, settingsPanel, dailyPanel }) if (p) HidePanelNow(p);
            fx.ClearAll();
            loadingCo = StartCoroutine(LoadingRoutine());
            SaveService.Load(OnSaveLoaded);
        }

        void OnDestroy() { YouTubePlayables.PauseRequested -= OnPlayablesPause; }

        /// <summary>YouTube is pausing us (ad, app in background, user leaving): save now, we may not come back.</summary>
        void OnPlayablesPause() { if (SaveService.Ready) SaveService.Save(); }

        void OnSaveLoaded()
        {
            AudioService.I.ApplySettings();   // saved Sound / Music toggles
            YouTubePlayables.SendScore(Data.level - 1);   // best score = levels completed, same value the save holds
        }

        /// <summary>Esc closes an open dialog (Playables design 2.6). Win and No-moves panels stay: they need a choice.</summary>
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && openPanel && openPanel != winPanel && openPanel != stuckPanel && !YouTubePlayables.InputBlocked)
                HidePanel(openPanel);
        }

        public bool PointerOverBoard(Vector2 screen) => RectTransformUtility.RectangleContainsScreenPoint(boardRect, screen, null);

        // ================================================================== home
        Coroutine loadingCo;
        /// <summary>Dev/capture: end the loading screen now and start the level.</summary>
        public void DebugSkipLoading() { if (loadingCo != null && SaveService.Ready) { StopCoroutine(loadingCo); loadingCo = null; UI_Play(); YouTubePlayables.GameReady(); } }

        /// <summary>Loading screen: bar fills, animals hop, then the current level starts.</summary>
        IEnumerator LoadingRoutine()
        {
            gameScreen.SetActive(false);
            homeScreen.SetActive(true);
            if (loadingTip) loadingTip.text = Tips[UnityEngine.Random.Range(0, Tips.Length)];
            if (loadingRunner) { loadingRunner.localScale = Vector3.one; loadingRunner.gameObject.SetActive(true); }
            float full = loadingFill ? ((RectTransform)loadingFill.parent).rect.width - 2f * loadingFill.anchoredPosition.x : 0f;   // same inset both ends
            yield return new WaitForEndOfFrame();
            YouTubePlayables.FirstFrameReady();   // the loading screen is on screen now
            const float dur = 1.2f;
            for (float t = 0; t < dur || !SaveService.Ready; t += Time.deltaTime)
            {
                float k = Mathf.Min(t / dur, SaveService.Ready ? 1f : 0.95f), e = k < 0.7f ? k * 0.85f / 0.7f : 0.85f + (k - 0.7f) / 0.3f * 0.15f;   // speeds up near the end
                float fw = Mathf.Max(loadingFill ? loadingFill.sizeDelta.y : 0f, full * e);   // never narrower than its two round caps
                if (loadingFill) loadingFill.sizeDelta = new Vector2(fw, loadingFill.sizeDelta.y);
                if (loadingRunner) loadingRunner.anchoredPosition = new Vector2(8f + fw, loadingRunner.anchoredPosition.y);
                if (loadingStatus) loadingStatus.text = $"Loading... {Mathf.RoundToInt(e * 100)}%";
                if (loadingAnimals != null && !ReducedMotion)
                    for (int i = 0; i < loadingAnimals.Length; i++)
                        loadingAnimals[i].localScale = new Vector3(1f, 1f + Mathf.Abs(Mathf.Sin(t * 4f + i * 1.1f)) * 0.06f, 1f);   // little happy bounce
                yield return null;
            }
            if (loadingFill) loadingFill.sizeDelta = new Vector2(full, loadingFill.sizeDelta.y);
            if (loadingStatus) loadingStatus.text = "Loading... 100%";
            art.world = LevelGenerator.WorldFor(Data.level);
            AudioService.I.PlayMusic(art.W(art.music));
            if (loadingRunner && loadingHome)   // the runner hops into its home
            {
                Vector3 a0 = loadingRunner.position, a1 = loadingHome.position;
                for (float t = 0; t < 0.3f; t += Time.deltaTime)
                {
                    float k = t / 0.3f;
                    loadingRunner.position = Vector3.Lerp(a0, a1, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 60f;
                    loadingRunner.localScale = Vector3.one * (1f - 0.6f * k);
                    yield return null;
                }
                loadingRunner.gameObject.SetActive(false);
                loadingHome.localScale = Vector3.one * 1.15f;
                StartCoroutine(Tween.Scale(loadingHome, Vector3.one, 0.2f, Ease.OutBack));
            }
            yield return new WaitForSeconds(0.2f);
            loadingCo = null;
            UI_Play();
            YouTubePlayables.GameReady();   // loading screen gone, the level takes input
        }

        void ShowHome()
        {
            if (!playLabel) { UI_Play(); return; }   // no home screen any more: go straight to the level
            gameScreen.SetActive(false);
            homeScreen.SetActive(true);
            int w = LevelGenerator.WorldFor(Data.level);
            art.world = w;
            background.sprite = art.W(art.backgrounds);
            AudioService.I.PlayMusic(art.W(art.music));
            playLabel.text = Loc.T("level", Data.level);
            homeCoinText.text = Data.coins.ToString();
            dailyLabel.text = Loc.T("daily");
            homeSet.sprite = art.Happy(w * Species.PerWorld + (Data.level % Species.PerWorld));
        }

        public void UI_Play() { isDaily = false; StartLevel(LoadLevel(Data.level)); }

        /// <summary>Editor/dev helper: jump straight to level n.</summary>
        public void DebugStartLevel(int n) { isDaily = false; StartLevel(LoadLevel(n)); }
        /// <summary>Dev/test: the solver plays the current level with the real animations.</summary>
        public void DebugAutoPlay() => StartCoroutine(AutoPlayRoutine());

        IEnumerator AutoPlayRoutine()
        {
            yield return new WaitForSeconds(0.5f);
            while (!won && gameScreen.activeSelf)
            {
                while (boardView.Busy) yield return null;
                if (won) break;
                var m = solver.Hint(board);
                if (!m.Valid || !boardView.DebugMove(m)) { Debug.LogWarning("[AutoPlay] no move"); yield break; }
                yield return new WaitForSeconds(0.25f);
            }
            Debug.Log("[AutoPlay] level finished");
        }

        public void UI_Home() { HidePanel(openPanel); fx.ClearAll(); UI_Play(); }

        LevelData LoadLevel(int n)
        {
            if (n - 1 < pack.levels.Count) return pack.levels[n - 1];
            return LevelGenerator.Generate(n);
        }

        // ================================================================== level
        void StartLevel(LevelData d)
        {
            level = d;
            won = false;
            homeScreen.SetActive(false);
            gameScreen.SetActive(true);
            HidePanel(openPanel);
            fx.ClearAll();

            board = Board.FromData(d);
            if (Data.relaxed) board.strings.Add(new List<Bead>());
            undoStack.Clear();
            freeUndo = 1; addUsed = false; usedUndo = false; levelCoins = 0;
            homeThisLevel.Clear(); newSpecies = -1;

            art.world = Mathf.Clamp(d.world, 0, 2);
            background.sprite = art.W(art.backgrounds);
            AudioService.I.PlayMusic(art.W(art.music));
            levelText.text = isDaily ? Loc.T("daily") : Loc.T("level", d.number);
            hardTag.SetActive(d.hard);
            coinText.text = Data.coins.ToString();

            goalShelf.Show(d.families > 0 ? d.families : CountSpecies(d), art);
            boardView.families = d.families > 0 ? d.families : CountSpecies(d);

            boardView.Build(board);
            RefreshTools();

            tutorialText.transform.parent.gameObject.SetActive(!isDaily && d.number <= 2);
            boardView.guide = Move.None; boardView.lastInput = Time.time;
            if (tutorialRoutine != null) StopCoroutine(tutorialRoutine);
            tutorialRoutine = !isDaily && d.number <= 3 ? StartCoroutine(Tutorial(d.number)) : null;
            if (!isDaily && d.number == 1) tutorialText.text = Loc.T("tutorial1");
            else if (!isDaily && d.number == 2) tutorialText.text = Loc.T("tutorial2");
        }

        static int CountSpecies(LevelData d)
        {
            var set = new HashSet<int>();
            foreach (var st in d.strings) foreach (var b in st.beads) set.Add(b.color);
            return set.Count;
        }

        Coroutine tutorialRoutine;

        /// <summary>Standard sort-game tutorial. Level 1: guided, the hand shows every move and only that move is
        /// accepted, step after step until the level is done. Levels 2-3: the hand shows the first move, then
        /// comes back only after 6 s without a touch. Later levels: Hint button only.</summary>
        IEnumerator Tutorial(int number)
        {
            yield return new WaitForSeconds(0.8f);
            bool guided = number == 1;
            bool first = true;
            while (!won)
            {
                while (boardView.Busy || !InputEnabled) { if (won) yield break; yield return null; }
                if (guided || first || (Time.time - boardView.lastInput > 6f && !boardView.HintShowing))
                {
                    var m = solver.Hint(board);
                    if (!m.Valid) yield break;
                    boardView.ShowHint(m, guided);
                    first = false;
                    int made = moveCount;
                    while (moveCount == made && !won)
                    {   // a cancelled drag hides the hand: show it again (guided at once, otherwise after 6 s idle)
                        if (!boardView.HintShowing && !boardView.Busy && InputEnabled && Time.time - boardView.lastInput > (guided ? 0.8f : 6f))
                            boardView.ShowHint(m, guided);
                        yield return null;
                    }
                    boardView.guide = Move.None;
                    boardView.StopHint();
                    yield return new WaitForSeconds(0.25f);
                }
                yield return null;
            }
        }

        int moveCount;

        IEnumerator AutoHint(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!won && !boardView.Busy) { var m = solver.Hint(board); if (m.Valid) boardView.ShowHint(m); }
        }

        public MoveResult CommitMove(Move m)
        {
            undoStack.Add(board.Clone());
            moveCount++;
            var res = board.Apply(m);
            if (res.completedString >= 0) undoStack.Clear();   // a family that went home cannot be undone
            // the tutorial banner stays for the whole guided level (standard tutorial)
            return res;
        }

        public void AfterMove(MoveResult res)
        {
            RefreshTools();
            if (board.IsWon()) StartCoroutine(WinRoutine());
            else if (!board.HasAnyMove()) ShowStuck();
        }

        /// <summary>A family went home: a mini home flies to the goal shelf; first time = new album entry.</summary>
        public IEnumerator OnFamilyHome(int species, RectTransform home)
        {
            homeThisLevel.Add(species);
            if (Data.familiesHome[species]++ == 0 && newSpecies < 0) newSpecies = species;
            levelCoins += 5;
            var target = goalShelf.NextSlot;
            yield return fx.FlyRect(home, target.position, target.rect.width);   // the real home flies up, not a copy
            AudioService.I.Play(art.ding);
            yield return goalShelf.Fill(species, art);
        }

        IEnumerator WinRoutine()
        {
            won = true;
            yield return new WaitForSeconds(0.5f);
            levelCoins += 10 + (usedUndo ? 0 : 10);
            Data.coins += levelCoins;
            if (isDaily) RegisterDailyWin();
            else
            {
                AdService.OnLevelWon(level.number);
                Data.level = Mathf.Max(Data.level, level.number + 1);
            }
            SaveService.Save();
            YouTubePlayables.SendScore(Data.level - 1);

            AudioService.I.Play(art.jingle);
            Haptics.Play(30, 50, 30);
            fx.Confetti();

            winTitle.text = Loc.T("win_title");
            for (int i = 0; i < winSets.Length; i++)
            {
                bool on = i < homeThisLevel.Count;
                winSets[i].gameObject.SetActive(on);
                if (on) { winSets[i].sprite = art.Happy(homeThisLevel[i]); winSets[i].transform.localScale = Vector3.zero; }
            }
            winCoins.text = levelCoins.ToString();
            if (winDoubleAmount) winDoubleAmount.text = (levelCoins * 2).ToString();
            bool worldEnd = !isDaily && level.number % LevelGenerator.LevelsPerWorld == 0 && level.number <= 75;
            winChapter.gameObject.SetActive(newSpecies >= 0 || worldEnd);
            if (newSpecies >= 0) winChapter.text = Loc.T("new_animal", Species.Name[newSpecies]) + "\n" + Species.Fact[newSpecies];
            else if (worldEnd) winChapter.text = Loc.T("world_done", Species.WorldName[Mathf.Clamp(level.number / 25 - 1, 0, 2)]);
            doubleButton.gameObject.SetActive(true);
            ShowPanel(winPanel);
            for (int i = 0; i < homeThisLevel.Count && i < winSets.Length; i++)
            {
                StartCoroutine(Tween.Scale(winSets[i].transform, Vector3.one, 0.35f, Ease.OutBack, 0.25f + i * 0.08f));
                StartCoroutine(Wave(winSets[i].transform, 0.7f + i * 0.08f));
            }
        }

        /// <summary>Gentle side-to-side wave of a family member on the win panel.</summary>
        IEnumerator Wave(Transform t, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (ReducedMotion) yield break;
            float ph = UnityEngine.Random.value * 6f;
            while (t && t.gameObject.activeInHierarchy)
            {
                t.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 4f + ph) * 7f);
                yield return null;
            }
        }

        public void UI_Next()
        {
            HidePanel(winPanel);
            AdService.ShowInterstitialIfDue();   // natural break: win screen -> next level
            if (isDaily) { ShowHome(); return; }
            StartLevel(LoadLevel(Data.level));
        }

        public void UI_DoubleCoins()
        {
            AdService.RequestRewarded("double_coins", () =>
            {
                Data.coins += levelCoins;
                coinText.text = Data.coins.ToString();
                doubleButton.gameObject.SetActive(false);
                SaveService.Save();
                UI_Next();   // Grill Sort: "Claim x2" claims and continues
            });
        }

        // ================================================================== tools
        void RefreshTools()
        {
            bool relaxed = Data.relaxed;
            undoTool.Set(undoStack.Count > 0, relaxed ? 0 : freeUndo, !relaxed);
            hintTool.Set(true, 0, true);
            addTool.Set(!addUsed && board.Count < boardView.strings.Length, 0, true);
            restartTool.Set(true, 0, false);
        }

        public void UI_Undo()
        {
            if (boardView.Busy || undoStack.Count == 0) return;
            if (Data.relaxed || freeUndo > 0) { if (!Data.relaxed) freeUndo--; DoUndo(); }
            else AdService.RequestRewarded("extra_undo", DoUndo);
        }

        void DoUndo()
        {
            moveCount++;   // the tutorial recomputes its hint for the restored board
            board = undoStack[undoStack.Count - 1];
            undoStack.RemoveAt(undoStack.Count - 1);
            usedUndo = true;
            boardView.Build(board);
            AudioService.I.Play(art.swingBack ? art.swingBack : art.thud, 1.1f, 0.7f);
            RefreshTools();
        }

        public void UI_Hint()
        {
            if (boardView.Busy) return;
            AdService.RequestRewarded("hint", () =>
            {
                var m = solver.Hint(board);
                if (m.Valid) boardView.ShowHint(m);
                else StartCoroutine(Tween.Pulse(restartTool.transform, 0.2f, 0.4f));
            });
        }

        public void UI_AddString()
        {
            if (boardView.Busy || addUsed || board.Count >= boardView.strings.Length) return;
            AdService.RequestRewarded("add_string", () =>
            {
                addUsed = true;
                board.strings.Add(new List<Bead>());
                foreach (var b in undoStack) b.strings.Add(new List<Bead>());
                boardView.Build(board);
                RefreshTools();
            });
        }

        public void UI_Restart()
        {
            if (boardView.Busy) return;
            StartLevel(level);
        }

        // ================================================================== stuck
        void ShowStuck()
        {
            bool canUndo = undoStack.Count > 0;
            stuckUndo.SetEnabled(canUndo);
            stuckUndoAd.SetActive(canUndo && freeUndo <= 0 && !Data.relaxed);
            bool canAdd = !addUsed && board.Count < boardView.strings.Length;
            stuckAdd.SetEnabled(canAdd);
            stuckAddAd.SetActive(canAdd);
            ShowPanel(stuckPanel);
        }

        public void UI_StuckUndo() { HidePanel(stuckPanel); UI_Undo(); }
        public void UI_StuckAdd() { HidePanel(stuckPanel); UI_AddString(); }
        public void UI_StuckRestart() { HidePanel(stuckPanel); UI_Restart(); }
        public void UI_SettingsRestart() { HidePanel(settingsPanel); UI_Restart(); }

        // ================================================================== album
        public void UI_Album()
        {
            int found = 0;
            for (int c = 0; c < Species.Count && c < albumCells.Length; c++)
            {
                var cell = albumCells[c];
                bool known = Data.familiesHome[c] > 0;
                if (known) found++;
                cell.image.sprite = art.Animal(c);
                cell.image.color = known ? Color.white : new Color(0.29f, 0.22f, 0.17f, 0.55f);   // silhouette
                cell.sparkleFrame.gameObject.SetActive(false);
                cell.label.text = known ? Species.Name[c] : "?";
            }
            albumTotal.text = Loc.T("made", found);
            albumFact.text = Loc.T("album_hint");
            ShowPanel(albumPanel);
        }

        /// <summary>Album cell tapped: show the true fact for a discovered animal.</summary>
        public void UI_AlbumCell(int c)
        {
            AudioService.I.Play(art.tap);
            albumFact.text = Data.familiesHome[c] > 0 ? Species.Name[c] + ": " + Species.Fact[c] : Loc.T("album_locked");
        }

        // ================================================================== settings
        public void UI_Settings()
        {
            RefreshSettings();
            ShowPanel(settingsPanel);
        }

        void RefreshSettings()
        {
            soundRow.Set(Data.sound); musicRow.Set(Data.music); vibrationRow.Set(Data.vibration); relaxedRow.Set(Data.relaxed);
        }

        public void UI_ToggleSound() { Data.sound = !Data.sound; AfterSetting(); }
        public void UI_ToggleMusic() { Data.music = !Data.music; AfterSetting(); }
        public void UI_ToggleVibration() { Data.vibration = !Data.vibration; AfterSetting(); if (Data.vibration) Haptics.Play(20); }
        public void UI_ToggleRelaxed() { Data.relaxed = !Data.relaxed; AfterSetting(); }
        void AfterSetting() { SaveService.Save(); AudioService.I.ApplySettings(); RefreshSettings(); if (gameScreen.activeSelf) RefreshTools(); }

        // ================================================================== daily
        static string Today => DateTime.Now.ToString("yyyy-MM-dd");
        static string Yesterday => DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");

        int EffectiveStreak => (Data.lastDailyDate == Today || Data.lastDailyDate == Yesterday) ? Data.dailyStreak : 0;

        public void UI_Daily()
        {
            int streak = EffectiveStreak;
            int inWeek = streak == 0 ? 0 : ((streak - 1) % 7) + 1;
            bool doneToday = Data.lastDailyDate == Today;
            for (int i = 0; i < 7; i++)
            {
                bool done = i < inWeek;
                dayCells[i].check.gameObject.SetActive(done);
                dayCells[i].circle.color = done ? Palette.Valid : (i == inWeek && !doneToday ? Palette.Action : Palette.Cream);
                dayCells[i].charm.gameObject.SetActive(i == 6);
            }
            dailyStreak.text = Loc.T("streak", streak);
            dailyPlay.SetEnabled(!doneToday);
            dailyPlayLabel.text = doneToday ? Loc.T("daily_done") : Loc.T("play");
            ShowPanel(dailyPanel);
        }

        public void UI_PlayDaily()
        {
            if (Data.lastDailyDate == Today) return;
            HidePanel(dailyPanel);
            isDaily = true;
            StartLevel(LevelGenerator.Daily(DateTime.Now.Date));
        }

        void RegisterDailyWin()
        {
            Data.dailyStreak = Data.lastDailyDate == Yesterday ? Data.dailyStreak + 1 : 1;
            Data.lastDailyDate = Today;
            if (Data.dailyStreak % 7 == 0) levelCoins += 50;
        }

        // ================================================================== panels
        public void UI_ClosePanel() => HidePanel(openPanel);

        void ShowPanel(CanvasGroup p)
        {
            if (openPanel && openPanel != p) HidePanelNow(openPanel);
            openPanel = p;
            p.gameObject.SetActive(true);
            p.alpha = 0; p.interactable = true; p.blocksRaycasts = true;
            StartCoroutine(Tween.Fade(p, 1, 0.2f));
            var card = p.transform.childCount > 1 ? p.transform.GetChild(1) : p.transform;
            card.localScale = Vector3.one * 0.9f;
            StartCoroutine(Tween.Scale(card, Vector3.one, 0.3f, Ease.OutBack));
        }

        void HidePanel(CanvasGroup p)
        {
            if (!p) return;
            if (openPanel == p) openPanel = null;
            HidePanelNow(p);
        }

        static void HidePanelNow(CanvasGroup p)
        {
            p.alpha = 0; p.interactable = false; p.blocksRaycasts = false;
            p.gameObject.SetActive(false);
        }
    }
}
