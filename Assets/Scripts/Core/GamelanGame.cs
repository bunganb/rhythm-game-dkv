using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GamelanRhythm
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GamelanGame : MonoBehaviour
    {
        public SongDatabase database;
        [Header("Timing (seconds)")]
        [Range(0.01f, 0.20f)] public float perfectWindow = 0.090f;
        [Range(0.05f, 0.40f)] public float goodWindow = 0.220f;
        [Tooltip("Moves registered taps earlier or later to compensate for touchscreen latency. Positive values make taps count later.")]
        [Range(-0.20f, 0.20f)] public float inputTimingOffset;
        [Range(1f, 5f)] public float countdownSeconds = 3f;
        [Header("Optional feedback audio")]
        public AudioClip perfectSfx;
        public AudioClip goodSfx;
        public AudioClip missVoice;
        [Header("Menu Audio")]
        [SerializeField] AudioClip mainMenuMusic;
        [SerializeField] AudioClip uiButtonSfx;
        [SerializeField, Range(0f, 1f)] float uiButtonVolume = 1f;
        [Range(0, 1)] public float sfxVolume = 0.7f;
        [Header("Gameplay Mix")]
        [Range(0, 1)] public float musicVolume = 0.35f;
        [Range(0, 1)] public float instrumentNoteVolume = 1f;
        [Range(1f, 1.5f)] public float missVoiceCooldown = 1.25f;
        [SerializeField] bool gameplayStageMode;
        [SerializeField] RectTransform gameplayHudRoot;
        [SerializeField] Sprite[] rhythmNoteSprites = new Sprite[7];
        [SerializeField] AudioClip[] pekingNoteSounds = new AudioClip[7];
        [SerializeField] AudioClip[] saronNoteSounds = new AudioClip[7];
        static string pendingGameplaySongId = "teye_sosbud_easy";
        const float FixedAspect = 16f / 9f;
        static int lastLayoutScreenWidth = -1;
        static int lastLayoutScreenHeight = -1;
        static Rect lastLayoutSafeArea;
        static Canvas letterboxCanvas;
        static readonly RectTransform[] letterboxBars = new RectTransform[4];
        struct AuthoredAnchors
        {
            public Vector2 min;
            public Vector2 max;
            public AuthoredAnchors(Vector2 anchorMin, Vector2 anchorMax) { min = anchorMin; max = anchorMax; }
        }
        static readonly Dictionary<RectTransform, AuthoredAnchors> authoredCanvasAnchors =
            new Dictionary<RectTransform, AuthoredAnchors>();

        enum Page { Menu, Songs, Setup, Playing, Results }
        Page page;
        SongData selectedSong;
        RhythmSession session;
        readonly List<Image> noteImages = new List<Image>();
        readonly List<Image> approachCircles = new List<Image>();
        bool[] noteHitAnimating = new bool[0];
        readonly PlayerView[] views = new PlayerView[2];
        [SerializeField] RectTransform safeRoot;
        Rect lastSafeArea;
        [SerializeField] GameObject menuPage, songsPage, setupPage, playPage, resultsPage;
        [SerializeField] RectTransform songList;
        [SerializeField] Button songButtonTemplate;
        [SerializeField] TMP_Text countdownLabel, progressLabel, resultOne, resultTwo, errorLabel;
        Animator parallaxAnimator;
        CanvasGroup menuCanvasGroup, songsCanvasGroup;
        Button parallaxClickArea;
        Button authoredPlayButton, authoredExitButton;
        bool usesAuthoredMenu;
        bool parallaxDown, parallaxTransitioning;
        const float ParallaxDuration = 1.25f;
        const float ParallaxPageSwapTime = 0.28f;
        AudioSource music, effects, voice, pekingNotes, saronNotes;
        double dspStart;
        double lastVoiceDsp = -100;
        float lastNoteTime;
        bool interruptedByPause;

        static readonly Color Background = new Color(0.055f, 0.083f, 0.12f);
        static readonly Color PanelColor = new Color(0.10f, 0.16f, 0.22f);
        static readonly Color Gold = new Color(1f, 0.77f, 0.31f);
        static readonly Color Aqua = new Color(0.33f, 0.87f, 0.83f);

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            ApplyFixedResolutionLayout(true);
            var authoredCanvas = transform.Find("Game Canvas");
            usesAuthoredMenu = authoredCanvas != null && FindNamed(authoredCanvas, "Play") != null &&
                               FindNamed(authoredCanvas, "Exit") != null;
            if (database == null) database = Resources.Load<SongDatabase>("SongDatabase");
            music = gameObject.AddComponent<AudioSource>();
            effects = gameObject.AddComponent<AudioSource>();
            voice = gameObject.AddComponent<AudioSource>();
            pekingNotes = gameObject.AddComponent<AudioSource>();
            saronNotes = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = effects.playOnAwake = voice.playOnAwake =
                pekingNotes.playOnAwake = saronNotes.playOnAwake = false;
            pekingNotes.spatialBlend = saronNotes.spatialBlend = 0f;
            pekingNotes.dopplerLevel = saronNotes.dopplerLevel = 0f;
            pekingNotes.priority = saronNotes.priority = 0;
            music.volume = musicVolume;
            pekingNotes.volume = saronNotes.volume = instrumentNoteVolume;
            PreloadInstrumentNotes(pekingNoteSounds);
            PreloadInstrumentNotes(saronNoteSounds);
            if (gameplayStageMode)
            {
                EnsureEventSystem();
                var playerOne = FindNamed(gameplayHudRoot, "Player 1");
                var playerTwo = FindNamed(gameplayHudRoot, "Player 2");
                if (gameplayHudRoot == null || playerOne == null || playerTwo == null)
                {
                    Debug.LogError("Gameplay HUD UI needs Player 1 and Player 2 objects with clickable Key buttons.", this);
                    enabled = false;
                    return;
                }
                views[0] = new PlayerView(this, playerOne, 1, true);
                views[1] = new PlayerView(this, playerTwo, 2, true);
                page = Page.Setup;
                return;
            }
            if (usesAuthoredMenu)
            {
                // The menu scene owns its Canvas hierarchy. Do not recreate the
                // old generated Safe Area or menu pages when those references are empty.
                EnsureEventSystem();
            }
            else if (safeRoot == null) BuildUi();
            else BindSceneUi();
            ApplyFixedResolutionLayout(true);
            BindParallaxUi();
            // This authored menu has its own level select canvas. Let that
            // screen flow own PLAY while keeping the existing gameplay flow
            // available for scenes that do not have a level select canvas.
            if (usesAuthoredMenu && transform.Find("Level Select Canvas") != null &&
                GetComponent<LevelSelectTransition>() == null)
                gameObject.AddComponent<LevelSelectTransition>();
            if (usesAuthoredMenu)
            {
                var levelTransition = GetComponent<LevelSelectTransition>();
                if (levelTransition != null) levelTransition.ConfigureAudio(mainMenuMusic, uiButtonSfx, uiButtonVolume);
                BackgroundAudio.ConfigureButtonSound(uiButtonSfx, uiButtonVolume);
                BackgroundAudio.PlayMusic(mainMenuMusic);
            }
            BindButtons();
            Show(Page.Menu);
        }

        // Called by the editor builder. All UI objects are saved in the scene and remain editable.
        public void GenerateEditableUi()
        {
            BuildUi();
            menuPage.SetActive(true);
            songsPage.SetActive(false);
            setupPage.SetActive(false);
            playPage.SetActive(false);
            resultsPage.SetActive(false);
        }

        public void BeginGameplayStage()
        {
            if (!gameplayStageMode) return;
            if (database == null) database = Resources.Load<SongDatabase>("SongDatabase");
            selectedSong = null;
            if (database != null)
                selectedSong = database.songs.Find(song => song != null && song.songId == pendingGameplaySongId);
            if (selectedSong == null && database != null)
                selectedSong = database.songs.Find(song => song != null && ChartValidator.TryLoad(song, out _, out _));
            if (selectedSong == null)
            {
                Debug.LogError("No valid song is available for the gameplay HUD.", this);
                return;
            }
            StartSong();
        }

        public static void SelectGameplaySong(string songId)
        {
            if (!string.IsNullOrEmpty(songId)) pendingGameplaySongId = songId;
        }

        public void PreserveSelectedSongForReplay()
        {
            if (selectedSong != null && !string.IsNullOrEmpty(selectedSong.songId))
                pendingGameplaySongId = selectedSong.songId;
        }

        void BindSceneUi()
        {
            var zones = playPage.transform;
            views[0] = new PlayerView(this, zones.Find("Player 1"), 1);
            views[1] = new PlayerView(this, zones.Find("Player 2"), 2);
            var module = GetComponentInChildren<InputSystemUIInputModule>(true);
            if (module != null) module.AssignDefaultActions();
        }

        void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var eventGo = new GameObject("EventSystem", typeof(EventSystem));
            eventGo.transform.SetParent(transform, false);
            eventGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        void BindButtons()
        {
            if (usesAuthoredMenu)
            {
                var authoredCanvas = transform.Find("Game Canvas");
                if (GetComponent<LevelSelectTransition>() == null)
                    Bind(authoredCanvas.gameObject, "Play", OpenSongs);
                Bind(authoredCanvas.gameObject, "Exit", ExitGame);
            }
            else
            {
                Bind(menuPage, "Play", OpenSongs);
                Bind(menuPage, "Exit", ExitGame);
            }
            Bind(songsPage, "Back", OpenMenu);
            Bind(setupPage, "Start", StartSong);
            Bind(setupPage, "Back", OpenSongs);
            Bind(resultsPage, "Replay", StartSong);
            Bind(resultsPage, "Menu", OpenMenu);
            if (parallaxClickArea != null)
            {
                parallaxClickArea.onClick.RemoveListener(ScrollParallaxDown);
                parallaxClickArea.onClick.AddListener(ScrollParallaxDown);
            }
        }

        void BindParallaxUi()
        {
            var authoredCanvas = transform.Find("Game Canvas");
            Transform canvasRoot = authoredCanvas;
            if (canvasRoot == null)
            {
                if (safeRoot == null || safeRoot.parent == null) return;
                canvasRoot = safeRoot.parent;
            }
            parallaxAnimator = canvasRoot.GetComponent<Animator>();
            menuCanvasGroup = menuPage != null ? menuPage.GetComponent<CanvasGroup>() : null;
            songsCanvasGroup = songsPage != null ? songsPage.GetComponent<CanvasGroup>() : null;
            var clickArea = canvasRoot.Find("Parallax Click Area");
            if (clickArea != null) parallaxClickArea = clickArea.GetComponent<Button>();
            if (usesAuthoredMenu)
            {
                var play = FindNamed(canvasRoot, "Play");
                var exit = FindNamed(canvasRoot, "Exit");
                authoredPlayButton = play != null ? play.GetComponent<Button>() : null;
                authoredExitButton = exit != null ? exit.GetComponent<Button>() : null;
            }
            if (parallaxAnimator != null) parallaxAnimator.Rebind();
        }

        static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindNamed(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static Transform FindNamedIgnoreCase(Transform root, string name)
        {
            if (root == null) return null;
            if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindNamedIgnoreCase(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static Image FindImageNamed(Transform root, string name)
        {
            var found = FindNamedIgnoreCase(root, name);
            return found != null ? found.GetComponent<Image>() : null;
        }

        static void Bind(GameObject pageRoot, string buttonName, Action action)
        {
            if (pageRoot == null) return;
            var target = FindNamed(pageRoot.transform, buttonName);
            if (target == null) return;
            var button = target.GetComponent<Button>();
            if (button == null) return;
            if (button.onClick.GetPersistentEventCount() > 0) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => action());
        }

        public void OpenMenu()
        {
            if (parallaxTransitioning) return;
            if (parallaxAnimator != null && parallaxDown)
            {
                parallaxTransitioning = true;
                SetParallaxButtonsInteractable(false);
                parallaxAnimator.SetTrigger("SlideTop");
                StartCoroutine(FinishReturnToTop());
                return;
            }
            Show(Page.Menu);
            RefreshParallaxClickArea();
        }
        public void ExitGame()
        {
            // The menu's EXIT button also serves as the way back from the scrolled layout.
            if (parallaxDown)
            {
                OpenMenu();
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            ApplyFixedResolutionLayout(false);
            if (safeRoot != null && Screen.safeArea != lastSafeArea) ApplySafeArea();
            if (page != Page.Playing || session == null) return;
            double elapsed = AudioSettings.dspTime - dspStart;
            float songTime = (float)elapsed - selectedSong.chartAudioOffset;
            float judgmentTime = songTime + inputTimingOffset;
            if (countdownLabel != null)
                countdownLabel.text = elapsed < 0 ? Math.Max(1, (int)Math.Ceiling(-elapsed)).ToString() : elapsed < 0.55 ? "GO!" : "";
            if (progressLabel != null)
                progressLabel.text = elapsed < 0.55 ? "" : Math.Max(0, songTime).ToString("0.0") + " / " + lastNoteTime.ToString("0.0") + "s";
            session.Expire(judgmentTime, OnMiss);
            for (int i = 0; i < noteImages.Count; i++)
            {
                var image = noteImages[i];
                if (image == null) continue;
                var note = session.chart.notes[i];
                bool hitAnimating = i < noteHitAnimating.Length && noteHitAnimating[i];
                var circle = i < approachCircles.Count ? approachCircles[i] : null;
                if (hitAnimating) continue;
                float travel = selectedSong.noteTravelDuration;
                bool visible = !session.resolved[i] && songTime >= note.time - travel && songTime <= note.time + goodWindow;
                if (image.gameObject.activeSelf != visible) image.gameObject.SetActive(visible);
                if (circle != null && circle.gameObject.activeSelf != visible) circle.gameObject.SetActive(visible);
                if (visible)
                {
                    float t = (songTime - (note.time - travel)) / travel;
                    var view = views[note.playerId - 1];
                    view.PositionNote(image.rectTransform, t);
                    view.AnimateNoteTravel(image, t);
                    if (circle != null)
                    {
                        view.PositionNote(circle.rectTransform, t);
                        view.ScaleApproachCircle(circle, t);
                    }
                }
            }
            double audioEnd = selectedSong.audioClip == null ? 0 : selectedSong.audioClip.length;
            if (session.Complete && elapsed > Math.Max(lastNoteTime + selectedSong.chartAudioOffset + goodWindow + 0.35f, audioEnd)) Finish();
        }

        void OnApplicationPause(bool paused)
        {
            // The Unity Editor reports window focus changes as application pauses.
            // Keep Play Mode sessions alive while switching between Editor windows.
            if (Application.isEditor) return;

            if (paused && page == Page.Playing)
            {
                interruptedByPause = true;
                music.Stop();
            }
            else if (!paused && interruptedByPause)
            {
                interruptedByPause = false;
                session = null;
                Show(Page.Menu);
                const string message = "Song stopped when the app was paused. Start again from song selection.";
                Debug.LogWarning(message);
                if (errorLabel != null) errorLabel.text = message;
            }
        }

        void BuildUi()
        {
            var canvasGo = transform.Find("Game Canvas")?.gameObject;
            usesAuthoredMenu = canvasGo != null && FindNamed(canvasGo.transform, "Play") != null && FindNamed(canvasGo.transform, "Exit") != null;
            if (canvasGo == null)
            {
                canvasGo = new GameObject("Game Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(transform, false);
            }
            var canvas = canvasGo.GetComponent<Canvas>();
            if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }
            if (!usesAuthoredMenu)
            {
                Image fill = Ui.Image(canvasGo.transform, "Background", Background, Vector2.zero, Vector2.one);
                fill.raycastTarget = false;
            }
            safeRoot = FindNamed(canvasGo.transform, "Safe Area") as RectTransform;
            if (safeRoot == null) safeRoot = Ui.Rect(canvasGo.transform, "Safe Area", Vector2.zero, Vector2.one);
            ApplySafeArea();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventGo = new GameObject("EventSystem", typeof(EventSystem));
                eventGo.transform.SetParent(transform, false);
                eventGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            if (usesAuthoredMenu)
            {
                var menu = safeRoot.Find("Main Menu");
                if (menu == null) menu = Ui.Rect(safeRoot, "Main Menu", Vector2.zero, Vector2.one);
                menuPage = menu.gameObject;
                if (menuPage.GetComponent<CanvasGroup>() == null) menuPage.AddComponent<CanvasGroup>();
            }
            else menuPage = BuildMenu();
            songsPage = BuildSongs();
            setupPage = BuildSetup();
            playPage = BuildPlay();
            resultsPage = BuildResults();
            errorLabel = Ui.Text(safeRoot, "Error", "", 28, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.1f, 0.01f), new Vector2(0.9f, 0.1f));
            errorLabel.raycastTarget = false;
        }

        void ApplySafeArea()
        {
            if (safeRoot == null) return;
            lastSafeArea = Screen.safeArea;
            ApplyFixedResolutionLayout(true);
        }

        static void ApplyFixedResolutionLayout(bool force)
        {
            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0) return;
            Rect safeArea = Screen.safeArea;
            if (!force && width == lastLayoutScreenWidth && height == lastLayoutScreenHeight &&
                safeArea == lastLayoutSafeArea) return;

            lastLayoutScreenWidth = width;
            lastLayoutScreenHeight = height;
            lastLayoutSafeArea = safeArea;

            float screenAspect = (float)width / height;
            Rect viewport;
            if (screenAspect > FixedAspect)
            {
                float viewportWidth = height * FixedAspect;
                viewport = new Rect((width - viewportWidth) * 0.5f, 0f, viewportWidth, height);
            }
            else
            {
                float viewportHeight = width / FixedAspect;
                viewport = new Rect(0f, (height - viewportHeight) * 0.5f, width, viewportHeight);
            }

            // Keep the authored 16:9 UI centered in the game viewport. Applying
            // the device safe area here shifts the entire menu on tablets with
            // asymmetric landscape insets, even though the editor layout is centered.
            Vector2 anchorMin = new Vector2(viewport.xMin / width, viewport.yMin / height);
            Vector2 anchorMax = new Vector2(viewport.xMax / width, viewport.yMax / height);

            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var canvas in canvases)
            {
                if (canvas == null || canvas == letterboxCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                var scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                }
            }

            Canvas.ForceUpdateCanvases();

            foreach (var canvas in canvases)
            {
                if (canvas == null || canvas == letterboxCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                var canvasRect = canvas.transform as RectTransform;
                if (canvasRect == null) continue;
                float logicalWidth = canvasRect.rect.width;
                float logicalHeight = canvasRect.rect.height;
                if (logicalWidth <= 0f || logicalHeight <= 0f) continue;
                float frameLeft = (logicalWidth - 1920f) * 0.5f;
                float frameBottom = (logicalHeight - 1080f) * 0.5f;

                for (int i = 0; i < canvasRect.childCount; i++)
                {
                    var rect = canvasRect.GetChild(i) as RectTransform;
                    if (rect == null) continue;
                    if (!authoredCanvasAnchors.TryGetValue(rect, out var authored))
                    {
                        authored = new AuthoredAnchors(rect.anchorMin, rect.anchorMax);
                        authoredCanvasAnchors.Add(rect, authored);
                    }

                    if (rect.name == "Safe Area")
                    {
                        rect.anchorMin = anchorMin;
                        rect.anchorMax = anchorMax;
                        rect.offsetMin = Vector2.zero;
                        rect.offsetMax = Vector2.zero;
                    }
                    else
                    {
                        rect.anchorMin = MapToFixedFrame(authored.min, logicalWidth, logicalHeight,
                            frameLeft, frameBottom);
                        rect.anchorMax = MapToFixedFrame(authored.max, logicalWidth, logicalHeight,
                            frameLeft, frameBottom);
                    }
                }
            }

            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.rect = new Rect(viewport.xMin / width, viewport.yMin / height,
                    viewport.width / width, viewport.height / height);
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = Color.black;
            }

            ApplyLetterboxBars(viewport, width, height);
        }

        static void ApplyLetterboxBars(Rect viewport, int screenWidth, int screenHeight)
        {
            if (letterboxCanvas == null)
            {
                var overlay = new GameObject("Fixed Aspect Letterbox", typeof(RectTransform), typeof(Canvas));
                DontDestroyOnLoad(overlay);
                letterboxCanvas = overlay.GetComponent<Canvas>();
                letterboxCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                letterboxCanvas.overrideSorting = true;
                letterboxCanvas.pixelPerfect = true;
                var sortingLayers = SortingLayer.layers;
                if (sortingLayers != null && sortingLayers.Length > 0)
                    letterboxCanvas.sortingLayerID = sortingLayers[sortingLayers.Length - 1].id;
                letterboxCanvas.sortingOrder = short.MaxValue;

                for (int i = 0; i < letterboxBars.Length; i++)
                {
                    var bar = new GameObject("Black Bar " + i, typeof(RectTransform), typeof(Image));
                    bar.transform.SetParent(overlay.transform, false);
                    var rect = bar.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    var image = bar.GetComponent<Image>();
                    image.color = Color.black;
                    image.raycastTarget = false;
                    letterboxBars[i] = rect;
                }
            }

            SetLetterboxBar(letterboxBars[0], 0f, 0f, viewport.xMin, screenHeight);
            SetLetterboxBar(letterboxBars[1], viewport.xMax, 0f, screenWidth - viewport.xMax, screenHeight);
            SetLetterboxBar(letterboxBars[2], viewport.xMin, 0f, viewport.width, viewport.yMin);
            SetLetterboxBar(letterboxBars[3], viewport.xMin, viewport.yMax, viewport.width, screenHeight - viewport.yMax);
        }

        static void SetLetterboxBar(RectTransform bar, float x, float y, float width, float height)
        {
            if (bar == null) return;
            bar.anchoredPosition = new Vector2(x, y);
            bar.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
            bar.gameObject.SetActive(width > 0.5f && height > 0.5f);
        }

        static Vector2 MapToFixedFrame(Vector2 anchor, float parentWidth, float parentHeight,
            float frameLeft, float frameBottom)
        {
            return new Vector2((frameLeft + anchor.x * 1920f) / parentWidth,
                (frameBottom + anchor.y * 1080f) / parentHeight);
        }

        GameObject BuildMenu()
        {
            var root = Ui.Rect(safeRoot, "Main Menu", Vector2.zero, Vector2.one).gameObject;
            Ui.Text(root.transform, "Title", "GAMELAN RHYTHM", 78, Gold, TextAlignmentOptions.Center,
                new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.85f));
            Ui.Text(root.transform, "Subtitle", "Two players  •  One screen  •  Timed notes", 32, Aqua, TextAlignmentOptions.Center,
                new Vector2(0.1f, 0.53f), new Vector2(0.9f, 0.62f));
            Ui.Button(root.transform, "Play", "PLAY", new Vector2(0.38f, 0.32f), new Vector2(0.62f, 0.45f), Gold, () => OpenSongs());
            Ui.Button(root.transform, "Exit", "EXIT", new Vector2(0.42f, 0.15f), new Vector2(0.58f, 0.24f), PanelColor, () => Application.Quit());
            return root;
        }

        GameObject BuildSongs()
        {
            var existing = safeRoot.Find("Song Selection");
            var root = existing != null ? existing.gameObject : Ui.Rect(safeRoot, "Song Selection", Vector2.zero, Vector2.one).gameObject;
            Ui.Text(root.transform, "Title", "SELECT A SONG", 56, Gold, TextAlignmentOptions.Center,
                new Vector2(0.1f, 0.78f), new Vector2(0.9f, 0.92f));
            songList = Ui.Rect(root.transform, "Song List", new Vector2(0.22f, 0.21f), new Vector2(0.78f, 0.75f));
            songButtonTemplate = Ui.Button(songList, "Song Entry Template", "SONG", new Vector2(0, 0.84f),
                new Vector2(1, 1), PanelColor, null);
            songButtonTemplate.gameObject.SetActive(false);
            Ui.Button(root.transform, "Back", "EXIT", new Vector2(0.03f, 0.04f), new Vector2(0.18f, 0.15f), PanelColor, () => Show(Page.Menu));
            return root;
        }

        GameObject BuildSetup()
        {
            var root = Ui.Rect(safeRoot, "Player Setup", Vector2.zero, Vector2.one).gameObject;
            Ui.Text(root.transform, "Title", "READY TO PLAY?", 62, Gold, TextAlignmentOptions.Center,
                new Vector2(0.1f, 0.76f), new Vector2(0.9f, 0.91f));
            Ui.Text(root.transform, "Players", "TOP: PLAYER 2  •  PEKING\n\nBOTTOM: PLAYER 1  •  SARON\n\nTap the numbered key when its note reaches the circle.",
                38, Color.white, TextAlignmentOptions.Center, new Vector2(0.18f, 0.32f), new Vector2(0.82f, 0.72f));
            Ui.Button(root.transform, "Start", "START", new Vector2(0.39f, 0.13f), new Vector2(0.61f, 0.25f), Gold, StartSong);
            Ui.Button(root.transform, "Back", "BACK", new Vector2(0.03f, 0.04f), new Vector2(0.18f, 0.15f), PanelColor, OpenSongs);
            return root;
        }

        GameObject BuildPlay()
        {
            var root = Ui.Rect(safeRoot, "Gameplay", Vector2.zero, Vector2.one).gameObject;
            views[0] = new PlayerView(this, root.transform, 1, "SARON", new Vector2(0, 0), new Vector2(1, 0.495f), false);
            views[1] = new PlayerView(this, root.transform, 2, "PEKING", new Vector2(0, 0.505f), new Vector2(1, 1), true);
            Ui.Image(root.transform, "Center Divider", Gold, new Vector2(0, 0.495f), new Vector2(1, 0.505f)).raycastTarget = false;
            countdownLabel = Ui.Text(root.transform, "Countdown", "", 90, Gold, TextAlignmentOptions.Center,
                new Vector2(0.43f, 0.42f), new Vector2(0.57f, 0.58f));
            progressLabel = Ui.Text(root.transform, "Progress", "", 23, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.41f, 0.485f), new Vector2(0.59f, 0.515f));
            return root;
        }

        GameObject BuildResults()
        {
            var root = Ui.Rect(safeRoot, "Results", Vector2.zero, Vector2.one).gameObject;
            Ui.Text(root.transform, "Title", "RESULTS", 66, Gold, TextAlignmentOptions.Center,
                new Vector2(0.1f, 0.82f), new Vector2(0.9f, 0.94f));
            resultOne = Ui.Text(root.transform, "Player 1 Results", "", 36, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.07f, 0.28f), new Vector2(0.48f, 0.8f));
            resultTwo = Ui.Text(root.transform, "Player 2 Results", "", 36, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.52f, 0.28f), new Vector2(0.93f, 0.8f));
            Ui.Button(root.transform, "Replay", "REPLAY", new Vector2(0.26f, 0.08f), new Vector2(0.46f, 0.2f), Gold, StartSong);
            Ui.Button(root.transform, "Menu", "MENU", new Vector2(0.54f, 0.08f), new Vector2(0.74f, 0.2f), PanelColor, () => Show(Page.Menu));
            return root;
        }

        void Show(Page next)
        {
            page = next;
            if (menuPage != null) menuPage.SetActive(next == Page.Menu);
            if (songsPage != null) songsPage.SetActive(next == Page.Songs);
            if (setupPage != null) setupPage.SetActive(next == Page.Setup);
            if (playPage != null) playPage.SetActive(next == Page.Playing);
            if (resultsPage != null) resultsPage.SetActive(next == Page.Results);
            if (next != Page.Playing) music.Stop();
            if (errorLabel != null) errorLabel.text = "";
            RefreshParallaxClickArea();
        }

        public void OpenSongs()
        {
            // A persistent Inspector event can still call OpenSongs from the
            // authored Play button. Route it to the level select flow instead
            // of touching the song list that belongs to the gameplay UI.
            if (transform.Find("Level Select Canvas") != null)
            {
                var levelSelect = GetComponent<LevelSelectTransition>();
                if (levelSelect == null) levelSelect = gameObject.AddComponent<LevelSelectTransition>();
                levelSelect.OpenLevelSelect();
                return;
            }

            if (parallaxTransitioning) return;
            if (parallaxAnimator != null && page == Page.Menu)
            {
                parallaxTransitioning = true;
                SetParallaxButtonsInteractable(false);
                OpenSongsNow();
                parallaxAnimator.SetTrigger("OpenSongs");
                StartCoroutine(FinishOpenSongs());
                return;
            }
            OpenSongsNow();
        }

        void OpenSongsNow()
        {
            if (songList == null)
            {
                Debug.LogError("Song list UI is missing from this scene.", this);
                return;
            }

            foreach (Transform child in songList)
                if (child != songButtonTemplate.transform) Destroy(child.gameObject);
            string databaseError = null;
            if (database == null || !database.Validate(out databaseError))
            {
                Show(Page.Songs);
                Error(database == null ? "SongDatabase missing. Run Tools > Gamelan Rhythm > Build MVP." : databaseError);
                return;
            }
            for (int i = 0; i < database.songs.Count; i++)
            {
                var song = database.songs[i];
                bool valid = ChartValidator.TryLoad(song, out _, out string validationError);
                float top = 1f - i * 0.19f;
                var button = Instantiate(songButtonTemplate, songList);
                button.gameObject.name = "Song " + i;
                button.gameObject.SetActive(true);
                button.image.color = valid ? PanelColor : new Color(0.28f, 0.15f, 0.17f);
                var rect = button.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0, top - 0.16f);
                rect.anchorMax = new Vector2(1, top);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                button.GetComponentInChildren<TMP_Text>().text = valid ? song.title + "  /  " + song.difficulty : song.title + "  (INVALID)";
                button.onClick.AddListener(() => { selectedSong = song; Show(Page.Setup); });
                button.interactable = valid;
                if (!valid) Debug.LogError(validationError, song);
            }
            Show(Page.Songs);
        }

        public void ScrollParallaxDown()
        {
            if (parallaxAnimator == null || page != Page.Menu || parallaxDown || parallaxTransitioning) return;
            parallaxTransitioning = true;
            SetParallaxButtonsInteractable(false);
            if (parallaxClickArea != null) parallaxClickArea.gameObject.SetActive(false);
            parallaxAnimator.SetTrigger("SlideDown");
            StartCoroutine(FinishScrollDown());
        }

        IEnumerator FinishScrollDown()
        {
            yield return new WaitForSecondsRealtime(ParallaxDuration);
            parallaxDown = true;
            parallaxTransitioning = false;
            if (menuCanvasGroup != null) menuCanvasGroup.interactable = true;
            if (songsCanvasGroup != null) songsCanvasGroup.interactable = false;
            if (authoredPlayButton != null) authoredPlayButton.interactable = true;
            if (authoredExitButton != null) authoredExitButton.interactable = true;
            RefreshParallaxClickArea();
        }

        IEnumerator FinishOpenSongs()
        {
            yield return new WaitForSecondsRealtime(ParallaxDuration);
            parallaxDown = true;
            parallaxTransitioning = false;
            if (menuCanvasGroup != null) menuCanvasGroup.interactable = false;
            if (songsCanvasGroup != null) songsCanvasGroup.interactable = true;
            if (authoredPlayButton != null) authoredPlayButton.interactable = false;
            if (authoredExitButton != null) authoredExitButton.interactable = false;
            RefreshParallaxClickArea();
        }

        IEnumerator FinishReturnToTop()
        {
            yield return new WaitForSecondsRealtime(ParallaxPageSwapTime);
            Show(Page.Menu);

            yield return new WaitForSecondsRealtime(ParallaxDuration - ParallaxPageSwapTime);
            parallaxDown = false;
            parallaxTransitioning = false;
            if (menuCanvasGroup != null) menuCanvasGroup.interactable = true;
            if (songsCanvasGroup != null) songsCanvasGroup.interactable = false;
            if (authoredPlayButton != null) authoredPlayButton.interactable = true;
            if (authoredExitButton != null) authoredExitButton.interactable = true;
            RefreshParallaxClickArea();
        }

        void SetParallaxButtonsInteractable(bool interactable)
        {
            if (menuCanvasGroup != null) menuCanvasGroup.interactable = interactable;
            if (songsCanvasGroup != null) songsCanvasGroup.interactable = interactable;
            if (authoredPlayButton != null) authoredPlayButton.interactable = interactable;
            if (authoredExitButton != null) authoredExitButton.interactable = interactable;
        }

        void RefreshParallaxClickArea()
        {
            if (parallaxClickArea != null)
                parallaxClickArea.gameObject.SetActive(page == Page.Menu && !parallaxTransitioning);
        }

        public void RestoreMenuAfterLevelSelect()
        {
            // LevelSelectTransition disables the whole main-menu Canvas while
            // it is away. Rebind its animator when returning so any parallax
            // clip/state left active before navigation cannot keep the menu
            // click area in a stale state.
            if (parallaxAnimator != null)
            {
                parallaxAnimator.Rebind();
                parallaxAnimator.Update(0f);
            }

            parallaxDown = false;
            parallaxTransitioning = false;
            page = Page.Menu;
            if (menuCanvasGroup != null) menuCanvasGroup.interactable = true;
            if (songsCanvasGroup != null) songsCanvasGroup.interactable = false;
            if (authoredPlayButton != null) authoredPlayButton.interactable = true;
            if (authoredExitButton != null) authoredExitButton.interactable = true;
            RefreshParallaxClickArea();
        }

        public void StartSong()
        {
            if (!ChartValidator.TryLoad(selectedSong, out var chart, out string error)) { Error(error); return; }
            session = new RhythmSession(chart) { perfectWindow = Mathf.Min(perfectWindow, goodWindow), goodWindow = goodWindow };
            lastNoteTime = chart.notes[chart.notes.Length - 1].time;
            lastVoiceDsp = -100;
            for (int i = 0; i < 2; i++) views[i].Reset();
            foreach (var image in noteImages) if (image != null) Destroy(image.gameObject);
            foreach (var circle in approachCircles) if (circle != null) Destroy(circle.gameObject);
            noteImages.Clear();
            approachCircles.Clear();
            noteHitAnimating = new bool[chart.notes.Length];
            foreach (var note in chart.notes)
            {
                var view = views[note.playerId - 1];
                approachCircles.Add(view.CreateApproachCircle());
                noteImages.Add(view.CreateNote(note.noteIndex));
            }
            music.Stop();
            music.clip = selectedSong.audioClip;
            music.volume = musicVolume;
            pekingNotes.volume = saronNotes.volume = instrumentNoteVolume;
            dspStart = AudioSettings.dspTime + (gameplayStageMode ? 0f : countdownSeconds);
            if (music.clip != null) music.PlayScheduled(dspStart);
            Show(Page.Playing);
        }

        public void Press(int playerId, int noteIndex)
        {
            if (page != Page.Playing || session == null) return;
            PlayInstrumentNote(playerId, noteIndex);
            float songTime = (float)(AudioSettings.dspTime - dspStart) - selectedSong.chartAudioOffset + inputTimingOffset;
            var judgment = session.Press(playerId, noteIndex, songTime, out int eventIndex);
            if (judgment == Judgment.None)
            {
                views[playerId - 1].WrongTap();
                PlayMissVoice();
                return;
            }
            views[playerId - 1].Judge(judgment, session.players[playerId - 1]);
            if (eventIndex >= 0 && eventIndex < noteImages.Count)
            {
                noteHitAnimating[eventIndex] = true;
                StartCoroutine(AnimateHitNote(eventIndex));
                views[playerId - 1].PlayHitEffects();
            }
            var clip = judgment == Judgment.Perfect ? perfectSfx : goodSfx;
            if (clip != null) effects.PlayOneShot(clip, sfxVolume);
        }

        IEnumerator AnimateHitNote(int eventIndex)
        {
            var image = noteImages[eventIndex];
            var circle = eventIndex < approachCircles.Count ? approachCircles[eventIndex] : null;
            if (image == null)
            {
                noteHitAnimating[eventIndex] = false;
                yield break;
            }

            image.gameObject.SetActive(true);
            if (circle != null) circle.gameObject.SetActive(true);
            Vector3 baseScale = image.rectTransform.localScale;
            Color baseColor = image.color;
            Color circleBaseColor = circle != null ? circle.color : Color.white;
            const float duration = 0.25f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float bounce = Mathf.Sin(t * Mathf.PI);
                image.rectTransform.localScale = baseScale * (1f + 0.24f * bounce);
                Color color = baseColor;
                color.a = baseColor.a * (1f - t);
                image.color = color;
                if (circle != null)
                {
                    Color circleColor = circleBaseColor;
                    circleColor.a = circleBaseColor.a * (1f - t);
                    circle.color = circleColor;
                }
                yield return null;
            }

            image.color = baseColor;
            image.rectTransform.localScale = baseScale;
            image.gameObject.SetActive(false);
            if (circle != null)
            {
                circle.color = circleBaseColor;
                circle.gameObject.SetActive(false);
            }
            noteHitAnimating[eventIndex] = false;
        }

        void PlayInstrumentNote(int playerId, int noteIndex)
        {
            AudioClip[] instrumentNotes = playerId == 1 ? saronNoteSounds : pekingNoteSounds;
            if (instrumentNotes == null || noteIndex < 1 || noteIndex > instrumentNotes.Length) return;
            var clip = instrumentNotes[noteIndex - 1];
            if (clip != null)
            {
                var source = playerId == 1 ? saronNotes : pekingNotes;
                source.PlayOneShot(clip);
            }
        }

        static void PreloadInstrumentNotes(AudioClip[] clips)
        {
            if (clips == null) return;
            foreach (var clip in clips)
                if (clip != null) clip.LoadAudioData();
        }

        void OnMiss(int eventIndex)
        {
            int player = session.chart.notes[eventIndex].playerId - 1;
            views[player].Judge(Judgment.Miss, session.players[player]);
            PlayMissVoice();
        }

        void PlayMissVoice()
        {
            double now = AudioSettings.dspTime;
            if (missVoice != null && now - lastVoiceDsp >= missVoiceCooldown)
            {
                voice.PlayOneShot(missVoice, sfxVolume);
                lastVoiceDsp = now;
            }
        }

        void Finish()
        {
            var one = session.players[0];
            var two = session.players[1];
            if (gameplayStageMode)
            {
                music.Stop();
                page = Page.Setup;
                if (playPage != null) playPage.SetActive(false);
                Debug.Log("Rhythm chart complete. Both player scores are stored in the completed session.", this);
                var transition = FindFirstObjectByType<GameplayPreparationTransition>();
                if (transition != null) transition.ShowAppreciation();
                else Debug.LogWarning("Gameplay finished, but no GameplayPreparationTransition was found to show Appreciation Canvas.", this);
                return;
            }
            resultOne.text = ResultBlock("PLAYER 1 • SARON", one);
            resultTwo.text = ResultBlock("PLAYER 2 • PEKING", two);
            Show(Page.Results);
        }

        static string ScoreLine(PlayerScore score) => score.score + " pts  •  " + (score.Accuracy * 100).ToString("0.0") + "%";
        static string ResultBlock(string title, PlayerScore score) => title + "\n\n" + ScoreLine(score) + "\n\n" +
            "Perfect  " + score.perfect + "\nGood  " + score.good + "\nMiss  " + score.miss + "\n\nMax combo  " + score.maxCombo;
        void Error(string message)
        {
            Debug.LogError(message);
            if (errorLabel != null) errorLabel.text = message;
        }

        sealed class PlayerView
        {
            readonly GamelanGame game;
            readonly int playerId;
            readonly RectTransform lane;
            readonly RectTransform hitTarget;
            readonly Image noteTemplate;
            readonly Vector3 noteBaseScale;
            readonly Color noteBaseColor;
            readonly Image circularTemplate;
            readonly Image circleWindTemplate;
            readonly Image hitVfxTemplate;
            readonly TMP_Text score, popup;
            readonly Image flash;
            readonly TMP_Text authoredFeedback;
            readonly Vector3 authoredFeedbackBaseScale;
            readonly Color authoredFeedbackBaseColor;
            readonly Color accent;
            Coroutine popupRoutine;
            Coroutine authoredFeedbackRoutine;

            public PlayerView(GamelanGame game, Transform parent, int id, string instrument, Vector2 min, Vector2 max, bool rotated)
            {
                this.game = game;
                playerId = id;
                accent = id == 1 ? Gold : Aqua;
                var zone = Ui.Image(parent, "Player " + id, id == 1 ? new Color(0.09f, 0.16f, 0.22f) : new Color(0.08f, 0.20f, 0.22f), min, max);
                zone.raycastTarget = false;
                if (rotated) zone.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
                Ui.Text(zone.transform, "Name", "P" + id + "  •  " + instrument, 35, accent, TextAlignmentOptions.Left,
                    new Vector2(0.06f, 0.79f), new Vector2(0.45f, 0.96f));
                score = Ui.Text(zone.transform, "Score", "0  •  COMBO 0", 30, Color.white, TextAlignmentOptions.Right,
                    new Vector2(0.56f, 0.79f), new Vector2(0.94f, 0.96f));
                lane = Ui.Rect(zone.transform, "Note Lane", new Vector2(0.18f, 0.45f), new Vector2(0.82f, 0.73f));
                Ui.Image(lane, "Track", new Color(0.035f, 0.07f, 0.11f), Vector2.zero, Vector2.one).raycastTarget = false;
                var target = Ui.Circle(lane, "Hit Target", accent, new Vector2(0.12f, 0.5f), new Vector2(0.12f, 0.5f));
                target.rectTransform.sizeDelta = new Vector2(96, 96);
                target.raycastTarget = false;
                var center = Ui.Circle(lane, "Target Center", new Color(0.035f, 0.07f, 0.11f),
                    new Vector2(0.12f, 0.5f), new Vector2(0.12f, 0.5f));
                center.rectTransform.sizeDelta = new Vector2(72, 72);
                center.raycastTarget = false;
                noteTemplate = Ui.Circle(lane, "Note Template", accent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                noteTemplate.rectTransform.sizeDelta = new Vector2(92, 92);
                noteTemplate.raycastTarget = false;
                Ui.Text(noteTemplate.transform, "Number", "1", 48, Background, TextAlignmentOptions.Center,
                    Vector2.zero, Vector2.one).raycastTarget = false;
                noteTemplate.gameObject.SetActive(false);
                popup = Ui.Text(zone.transform, "Judgment", "", 54, accent, TextAlignmentOptions.Center,
                    new Vector2(0.37f, 0.7f), new Vector2(0.63f, 0.9f));
                flash = Ui.Image(zone.transform, "Flash", new Color(accent.r, accent.g, accent.b, 0), new Vector2(0.17f, 0.44f), new Vector2(0.83f, 0.74f));
                flash.raycastTarget = false;
                for (int key = 1; key <= 7; key++)
                {
                    float left = 0.035f + (key - 1) * 0.135f;
                    var hit = Ui.Image(zone.transform, "Key " + key, new Color(0.17f, 0.25f, 0.3f),
                        new Vector2(left, 0.07f), new Vector2(left + 0.125f, 0.39f));
                    var face = Ui.Image(hit.transform, "Face", accent, new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.94f));
                    face.raycastTarget = false;
                    Ui.Text(face.transform, "Number", key.ToString(), 54, Background, TextAlignmentOptions.Center,
                        Vector2.zero, Vector2.one).raycastTarget = false;
                    var input = hit.gameObject.AddComponent<InstrumentKey>();
                    input.Initialize(game, id, key, face);
                }
            }

            public PlayerView(GamelanGame game, Transform zone, int id)
            {
                this.game = game;
                playerId = id;
                accent = id == 1 ? Gold : Aqua;
                lane = zone.Find("Note Lane").GetComponent<RectTransform>();
                noteTemplate = lane.Find("Note Template").GetComponent<Image>();
                score = zone.Find("Score").GetComponent<TMP_Text>();
                popup = zone.Find("Judgment").GetComponent<TMP_Text>();
                flash = zone.Find("Flash").GetComponent<Image>();
                foreach (var key in zone.GetComponentsInChildren<InstrumentKey>(true))
                {
                    int index = int.Parse(key.gameObject.name.Substring(4));
                    key.Initialize(game, id, index, key.transform.Find("Face").GetComponent<Image>());
                }
            }

            public PlayerView(GamelanGame game, Transform zone, int id, bool bindAuthoredButtons)
            {
                this.game = game;
                playerId = id;
                accent = id == 1 ? Gold : Aqua;
                var laneTransform = FindNamed(zone, "notes-slide") ?? FindNamed(zone, "Note Lane");
                lane = laneTransform as RectTransform;
                if (lane == null)
                    throw new InvalidOperationException(zone.name + " needs a notes-slide object with a RectTransform.");
                hitTarget = FindNamed(zone, "finish_note") as RectTransform;

                var authoredNote = FindNamedIgnoreCase(lane, "not");
                noteTemplate = authoredNote != null ? authoredNote.GetComponent<Image>() : lane.GetComponent<Image>();
                if (noteTemplate == null)
                    throw new InvalidOperationException(zone.name + "/notes-slide needs a child Image named Not to use as its note template.");
                noteBaseScale = noteTemplate.rectTransform.localScale;
                noteBaseColor = noteTemplate.color;
                noteTemplate.raycastTarget = false;
                noteTemplate.gameObject.SetActive(false);

                circularTemplate = FindImageNamed(lane, "circular");
                circleWindTemplate = FindImageNamed(lane, "circle_wind");
                hitVfxTemplate = FindImageNamed(lane, "hit_vfx");
                HideEffectTemplate(circularTemplate);
                HideEffectTemplate(circleWindTemplate);
                HideEffectTemplate(hitVfxTemplate);

                var scoreTransform = FindNamed(zone, "Score");
                score = scoreTransform != null ? scoreTransform.GetComponent<TMP_Text>() : null;
                var popupTransform = FindNamed(zone, "Judgment");
                popup = popupTransform != null ? popupTransform.GetComponent<TMP_Text>() : null;
                var flashTransform = FindNamed(zone, "Flash");
                flash = flashTransform != null ? flashTransform.GetComponent<Image>() : null;
                var feedbackTransform = FindNamed(zone, "Feedback");
                authoredFeedback = feedbackTransform != null ? feedbackTransform.GetComponent<TMP_Text>() : null;
                if (authoredFeedback != null)
                {
                    authoredFeedback.raycastTarget = false;
                    authoredFeedbackBaseScale = authoredFeedback.rectTransform.localScale;
                    authoredFeedbackBaseColor = authoredFeedback.color;
                    authoredFeedback.text = "";
                    authoredFeedback.gameObject.SetActive(false);
                }

                for (int key = 1; key <= 7; key++)
                {
                    var keyTransform = FindNamed(zone, "Key " + key);
                    if (keyTransform == null) continue;
                    var button = keyTransform.GetComponent<Button>();
                    var keyImage = keyTransform.GetComponent<Image>();
                    if (button == null || keyImage == null) continue;

                    var input = keyTransform.GetComponent<InstrumentKey>();
                    if (input == null) input = keyTransform.gameObject.AddComponent<InstrumentKey>();
                    input.Initialize(game, id, key, keyImage);
                }
            }

            public Image CreateNote(int key)
            {
                var image = UnityEngine.Object.Instantiate(noteTemplate, lane.parent);
                image.gameObject.name = "Note " + key;
                image.gameObject.SetActive(true);
                image.enabled = true;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.rectTransform.sizeDelta = noteTemplate.rectTransform.sizeDelta;
                image.rectTransform.localScale = noteBaseScale;
                Color initialColor = noteBaseColor;
                initialColor.a = 0f;
                image.color = initialColor;
                if (game.rhythmNoteSprites != null && key >= 1 && key <= game.rhythmNoteSprites.Length &&
                    game.rhythmNoteSprites[key - 1] != null)
                    image.sprite = game.rhythmNoteSprites[key - 1];
                image.gameObject.SetActive(false);
                return image;
            }

            public Image CreateApproachCircle()
            {
                if (circularTemplate == null) return null;
                var image = UnityEngine.Object.Instantiate(circularTemplate, lane.parent);
                image.gameObject.name = "Approach Circular";
                image.gameObject.SetActive(true);
                image.raycastTarget = false;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.rectTransform.sizeDelta = noteTemplate.rectTransform.sizeDelta;
                image.rectTransform.localScale = Vector3.one * 1.7f;
                image.gameObject.SetActive(false);
                return image;
            }

            public void PositionNote(RectTransform movingRect, float fraction)
            {
                float width = lane.rect.width;
                Transform coordinateSpace = lane.parent != null ? lane.parent : lane;
                Vector2 laneCenter = coordinateSpace.InverseTransformPoint(lane.position);
                Vector2 target = hitTarget != null
                    ? (Vector2)coordinateSpace.InverseTransformPoint(hitTarget.position)
                    : laneCenter + Vector2.left * width * 0.38f;
                movingRect.anchoredPosition = Vector2.Lerp(laneCenter, target, Mathf.Clamp01(fraction));
            }

            public void AnimateNoteTravel(Image image, float fraction)
            {
                float t = Mathf.Clamp01(fraction);
                float scale;
                if (t <= 0.5f)
                {
                    float grow = Mathf.SmoothStep(0f, 1f, t * 2f);
                    scale = Mathf.Lerp(0.72f, 1.12f, grow);
                }
                else
                {
                    float settle = Mathf.SmoothStep(0f, 1f, (t - 0.5f) * 2f);
                    scale = Mathf.Lerp(1.12f, 1f, settle);
                }

                float fadeIn = Mathf.SmoothStep(0f, 1f, t / 0.22f);
                image.rectTransform.localScale = noteBaseScale * scale;
                Color color = noteBaseColor;
                color.a *= fadeIn;
                image.color = color;
            }

            public void ScaleApproachCircle(Image circle, float fraction)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fraction));
                circle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, t);
            }

            public void PlayHitEffects()
            {
                if (hitTarget == null || (circleWindTemplate == null && hitVfxTemplate == null)) return;
                game.StartCoroutine(AnimateHitEffects());
            }

            IEnumerator AnimateHitEffects()
            {
                Transform coordinateSpace = lane.parent != null ? lane.parent : lane;
                Vector2 target = coordinateSpace.InverseTransformPoint(hitTarget.position);
                Image wind = CreateEffect(circleWindTemplate, "Hit Circle Wind", target);
                Image burst = CreateEffect(hitVfxTemplate, "Hit VFX", target);
                Quaternion windBaseRotation = wind != null ? wind.rectTransform.localRotation : Quaternion.identity;
                const float duration = 0.36f;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    if (wind != null)
                    {
                        float windT = Mathf.Clamp01(elapsed / 0.30f);
                        float eased = Mathf.SmoothStep(0f, 1f, windT);
                        wind.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.45f, eased);
                        wind.rectTransform.localRotation = windBaseRotation * Quaternion.Euler(0f, 0f, -420f * windT);
                        SetImageAlpha(wind, 1f - windT);
                    }
                    if (burst != null)
                    {
                        float burstT = Mathf.Clamp01((elapsed - 0.10f) / 0.24f);
                        burst.gameObject.SetActive(elapsed >= 0.10f);
                        float eased = Mathf.SmoothStep(0f, 1f, burstT);
                        burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.25f, eased);
                        SetImageAlpha(burst, elapsed < 0.10f ? 0f : 1f - burstT);
                    }
                    yield return null;
                }
                if (wind != null) UnityEngine.Object.Destroy(wind.gameObject);
                if (burst != null) UnityEngine.Object.Destroy(burst.gameObject);
            }

            Image CreateEffect(Image template, string objectName, Vector2 target)
            {
                if (template == null) return null;
                var image = UnityEngine.Object.Instantiate(template, lane.parent);
                image.gameObject.name = objectName;
                image.gameObject.SetActive(true);
                image.raycastTarget = false;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.rectTransform.anchoredPosition = target;
                image.rectTransform.localScale = Vector3.one * 0.4f;
                return image;
            }

            static void SetImageAlpha(Image image, float alpha)
            {
                Color color = image.color;
                color.a = alpha;
                image.color = color;
            }

            static void HideEffectTemplate(Image image)
            {
                if (image == null) return;
                image.raycastTarget = false;
                image.gameObject.SetActive(false);
            }

            public void Reset()
            {
                if (authoredFeedbackRoutine != null) game.StopCoroutine(authoredFeedbackRoutine);
                authoredFeedbackRoutine = null;
                if (authoredFeedback != null)
                {
                    authoredFeedback.rectTransform.localScale = authoredFeedbackBaseScale;
                    authoredFeedback.color = authoredFeedbackBaseColor;
                    authoredFeedback.text = "";
                    authoredFeedback.gameObject.SetActive(false);
                }
                if (score == null || popup == null || flash == null) return;
                score.text = "0  •  COMBO 0";
                popup.text = "";
                flash.color = new Color(accent.r, accent.g, accent.b, 0);
            }

            public void Judge(Judgment judgment, PlayerScore state)
            {
                if (judgment == Judgment.Perfect || judgment == Judgment.Good)
                    PopAuthoredFeedback(judgment == Judgment.Perfect ? "Jos!" : "Mantap!",
                        judgment == Judgment.Perfect ? Gold : Aqua);
                if (score == null) return;
                score.text = state.score + "  •  COMBO " + state.combo;
                string message = judgment == Judgment.Perfect ? "Jos!" : judgment == Judgment.Good ? "Mantap!" : "Aduh";
                Color color = judgment == Judgment.Perfect ? Gold : judgment == Judgment.Good ? Aqua : new Color(0.9f, 0.4f, 0.43f);
                Feedback(message, color, judgment == Judgment.Perfect ? 1f : 0.65f);
            }

            public void WrongTap()
            {
                var color = new Color(0.9f, 0.4f, 0.43f);
                PopAuthoredFeedback("Aduh", color);
                Feedback("Aduh", color, 0.15f);
            }

            void Feedback(string message, Color color, float strength)
            {
                if (popup == null || flash == null) return;
                if (popupRoutine != null) game.StopCoroutine(popupRoutine);
                popupRoutine = game.StartCoroutine(Animate(message, color, strength));
            }

            void PopAuthoredFeedback(string message, Color color)
            {
                if (authoredFeedback == null) return;
                if (authoredFeedbackRoutine != null) game.StopCoroutine(authoredFeedbackRoutine);
                authoredFeedbackRoutine = game.StartCoroutine(AnimateAuthoredFeedback(message, color));
            }

            IEnumerator AnimateAuthoredFeedback(string message, Color color)
            {
                authoredFeedback.gameObject.SetActive(true);
                authoredFeedback.text = message;
                authoredFeedback.color = color;
                const float popDuration = 0.22f;
                const float visibleDuration = 1.5f;
                float elapsed = 0f;
                while (elapsed < visibleDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float popT = Mathf.Clamp01(elapsed / popDuration);
                    float scale = popT < 0.7f
                        ? Mathf.Lerp(0.55f, 1.12f, popT / 0.7f)
                        : Mathf.Lerp(1.12f, 1f, (popT - 0.7f) / 0.3f);
                    authoredFeedback.rectTransform.localScale = authoredFeedbackBaseScale * scale;
                    float fade = Mathf.Clamp01((visibleDuration - elapsed) / 0.18f);
                    Color currentColor = color;
                    currentColor.a *= authoredFeedbackBaseColor.a * fade;
                    authoredFeedback.color = currentColor;
                    yield return null;
                }
                authoredFeedback.rectTransform.localScale = authoredFeedbackBaseScale;
                authoredFeedback.color = authoredFeedbackBaseColor;
                authoredFeedback.text = "";
                authoredFeedback.gameObject.SetActive(false);
                authoredFeedbackRoutine = null;
            }

            IEnumerator Animate(string message, Color color, float strength)
            {
                popup.text = message;
                popup.color = color;
                float duration = 0.34f;
                for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
                {
                    float t = time / duration;
                    popup.rectTransform.localScale = Vector3.one * (1.25f - 0.25f * Mathf.Clamp01(t * 4));
                    flash.color = new Color(color.r, color.g, color.b, strength * 0.22f * (1 - t));
                    yield return null;
                }
                popup.text = "";
                popup.rectTransform.localScale = Vector3.one;
                flash.color = new Color(color.r, color.g, color.b, 0);
                popupRoutine = null;
            }
        }
    }

    static class Ui
    {
        static Sprite circleSprite;

        public static Image Circle(Transform parent, string name, Color color, Vector2 min, Vector2 max)
        {
            var image = Image(parent, name, color, min, max);
            if (circleSprite == null) circleSprite = Resources.Load<Sprite>("Circle");
            if (circleSprite == null)
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.name = "Generated Circle";
                texture.filterMode = FilterMode.Bilinear;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                        byte alpha = (byte)(255 * Mathf.Clamp01(size / 2f - distance));
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                circleSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }
            image.sprite = circleSprite;
            return image;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Image(Transform parent, string name, Color color, Vector2 min, Vector2 max)
        {
            var rect = Rect(parent, name, min, max);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static TMP_Text Text(Transform parent, string name, string value, float size, Color color,
            TextAlignmentOptions alignment, Vector2 min, Vector2 max)
        {
            var rect = Rect(parent, name, min, max);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Max(14, size * 0.55f);
            label.fontSizeMax = size;
            label.raycastTarget = false;
            return label;
        }

        public static Button Button(Transform parent, string name, string caption, Vector2 min, Vector2 max,
            Color color, Action onClick)
        {
            var image = Image(parent, name, color, min, max);
            var button = image.gameObject.AddComponent<Button>();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            Text(image.transform, "Caption", caption, 38, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
