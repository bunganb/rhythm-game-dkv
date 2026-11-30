using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GamelanRhythm
{
    /// <summary>
    /// Slides between the editable Preparation and Intro Reveal canvases.
    /// Back returns to MainMenu and opens its Level Select screen.
    /// </summary>
    public sealed class GameplayPreparationTransition : MonoBehaviour
    {
        static bool enterFromLevelSelectOnNextLoad;

        [SerializeField] RectTransform preparationCanvas;
        [SerializeField] RectTransform introRevealCanvas;
        [SerializeField] RectTransform instrumentRevealCanvas;
        [SerializeField] RectTransform instrumentInfoCanvas;
        [SerializeField] RectTransform tutorial1Canvas;
        [SerializeField] RectTransform tutorial2Canvas;
        [SerializeField] RectTransform countdownCanvas;
        [SerializeField] RectTransform gameplayCanvas;
        [SerializeField] RectTransform appreciationCanvas;
        [SerializeField] RectTransform badgeCanvas;
        [SerializeField, Min(0.1f)] float slideDuration = 0.7f;
        [SerializeField, Min(0f)] float introRevealDuration = 4.1f;
        [SerializeField, Min(0f)] float instrumentPostPopDelay = 2f;
        [SerializeField, Min(0.01f)] float instrumentRevealPopDuration = 0.38f;
        [SerializeField, Min(0.01f)] float appreciationJuiceDuration = 0.42f;
        [SerializeField, Min(0.01f)] float badgeJuiceDuration = 0.42f;
        [SerializeField, Min(0.01f)] float countdownPopDuration = 0.32f;
        [SerializeField, Min(0f)] float countdownHoldDuration = 0.2f;
        [SerializeField, Min(0f)] float countdownStartDelay = 2f;
        [SerializeField, Min(1f)] float countdownPopScale = 1.2f;
        [SerializeField] string mainMenuSceneName = "MainMenu";
        [Header("Stage Music")]
        [SerializeField] AudioClip introRevealMusic;
        [SerializeField] AudioClip instrumentRevealMusic;
        [SerializeField] AudioClip appreciationMusic;
        [SerializeField] AudioClip badgeMusic;
        [SerializeField] AudioClip countdownSfx;
        [SerializeField, Range(0f, 1f)] float countdownSfxVolume = 1f;
        [SerializeField] AudioClip uiButtonSfx;
        [SerializeField, Range(0f, 1f)] float uiButtonVolume = 1f;

        CanvasGroup preparationGroup;
        RectTransform[] stages;
        CanvasGroup[] stageGroups;
        Vector2[] stageHomePositions;
        RectTransform currentStage;
        Vector2 preparationHomePosition;
        float slideDistance;
        bool isTransitioning;
        Transform startTextP1;
        Transform startTextP2;
        readonly Transform[] countdownP1 = new Transform[3];
        readonly Transform[] countdownP2 = new Transform[3];
        Vector3 startTextP1Scale;
        Vector3 startTextP2Scale;
        readonly Vector3[] countdownP1Scales = new Vector3[3];
        readonly Vector3[] countdownP2Scales = new Vector3[3];
        readonly List<Transform> instrumentLabels = new List<Transform>();
        readonly List<Transform> instrumentStars = new List<Transform>();
        readonly Dictionary<Transform, Vector3> instrumentRevealScales = new Dictionary<Transform, Vector3>();
        RectTransform appreciationBackground;
        RectTransform appreciationSeparator;
        RectTransform mascotP1;
        RectTransform mascotP2;
        RectTransform sangarP1;
        RectTransform sangarP2;
        RectTransform appreciateP1;
        RectTransform appreciateP2;
        RectTransform nextButton;
        RectTransform backButton;
        RectTransform replayButton;
        readonly Dictionary<RectTransform, Vector2> appreciationPositions = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, Vector3> appreciationScales = new Dictionary<RectTransform, Vector3>();
        readonly Dictionary<RectTransform, Vector2> appreciationPivots = new Dictionary<RectTransform, Vector2>();
        RectTransform badgeBackground;
        RectTransform badgeSeparator;
        RectTransform badgeP1Group;
        RectTransform badgeP2Group;
        RectTransform badgeSunburstP1;
        RectTransform badgeSunburstP2;
        RectTransform badgeImageP1;
        RectTransform badgeImageP2;
        RectTransform badgeLabelP1;
        RectTransform badgeLabelP2;
        RectTransform badgeNextButton;
        RectTransform badgeBackButton;
        readonly Dictionary<RectTransform, Vector2> badgePositions = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, Vector3> badgeScales = new Dictionary<RectTransform, Vector3>();

        void Awake()
        {
            if (preparationCanvas == null)
            {
                var found = transform.Find("Preparation Canvas");
                if (found != null) preparationCanvas = found as RectTransform;
            }
            if (introRevealCanvas == null)
            {
                var found = transform.Find("Intro Reveal Canvas");
                if (found != null) introRevealCanvas = found as RectTransform;
            }
            instrumentRevealCanvas = FindCanvas(instrumentRevealCanvas, "Instrument Reveal Canvas");
            instrumentInfoCanvas = FindCanvas(instrumentInfoCanvas, "Instrument Info Canvas");
            tutorial1Canvas = FindCanvas(tutorial1Canvas, "Tutorial 1 Canvas");
            tutorial2Canvas = FindCanvas(tutorial2Canvas, "Tutorial 2 Canvas");
            countdownCanvas = FindCanvas(countdownCanvas, "Countdown Canvas");
            gameplayCanvas = FindCanvas(gameplayCanvas, "Gameplay Canvas");
            if (gameplayCanvas == null)
                gameplayCanvas = FindCanvas(gameplayCanvas, "Gameplay HUD Canvas");
            appreciationCanvas = FindCanvas(appreciationCanvas, "Appreciation Canvas");
            badgeCanvas = FindCanvas(badgeCanvas, "Badge Canvas");

            if (preparationCanvas == null || introRevealCanvas == null)
            {
                Debug.LogError("GameplayPreparationTransition needs Preparation Canvas and Intro Reveal Canvas.", this);
                enabled = false;
                return;
            }

            stages = new[] { preparationCanvas, introRevealCanvas, instrumentRevealCanvas,
                instrumentInfoCanvas, tutorial1Canvas, tutorial2Canvas, countdownCanvas, gameplayCanvas,
                appreciationCanvas, badgeCanvas };
            stageGroups = new CanvasGroup[stages.Length];
            stageHomePositions = new Vector2[stages.Length];
            for (int i = 0; i < stages.Length; i++)
            {
                if (stages[i] == null) continue;
                stageHomePositions[i] = stages[i].anchoredPosition;
                stageGroups[i] = GetOrAddCanvasGroup(stages[i]);
                bool isPreparation = stages[i] == preparationCanvas;
                stages[i].gameObject.SetActive(isPreparation);
                SetGroup(stageGroups[i], isPreparation);
            }
            preparationGroup = GroupFor(preparationCanvas);
            preparationHomePosition = stageHomePositions[IndexOf(preparationCanvas)];
            slideDistance = 0f;
            foreach (var stage in stages)
                if (stage != null) slideDistance = Mathf.Max(slideDistance, stage.rect.width);
            if (slideDistance <= 0f) slideDistance = Screen.width;
            currentStage = preparationCanvas;
            BackgroundAudio.ConfigureButtonSound(uiButtonSfx, uiButtonVolume);
            BackgroundAudio.StopMusic();
            CacheCountdownElements();
            CacheInstrumentRevealElements();
            CacheAppreciationElements();
            CacheBadgeElements();
            var introBack = FindNamed(introRevealCanvas, "back-to-home");
            if (introBack != null) introBack.gameObject.SetActive(false);
            BindButtons();
            NextButtonHeartbeat.AttachToAllNextButtons();

            if (enterFromLevelSelectOnNextLoad)
            {
                enterFromLevelSelectOnNextLoad = false;
                StartCoroutine(SlidePreparationIn());
            }
        }

        RectTransform FindCanvas(RectTransform existing, string objectName)
        {
            if (existing != null) return existing;
            var found = FindNamed(transform, objectName);
            return found as RectTransform;
        }

        CanvasGroup GroupFor(RectTransform canvas)
        {
            for (int i = 0; i < stages.Length; i++)
                if (stages[i] == canvas) return stageGroups[i];
            return null;
        }

        int IndexOf(RectTransform canvas)
        {
            for (int i = 0; i < stages.Length; i++)
                if (stages[i] == canvas) return i;
            return -1;
        }

        public static void EnterFromLevelSelectAfterSceneLoad()
        {
            enterFromLevelSelectOnNextLoad = true;
        }

        static CanvasGroup GetOrAddCanvasGroup(RectTransform canvas)
        {
            var group = canvas.GetComponent<CanvasGroup>();
            return group != null ? group : canvas.gameObject.AddComponent<CanvasGroup>();
        }

        void CacheCountdownElements()
        {
            startTextP1 = FindNamed(countdownCanvas, "start-text-p1");
            startTextP2 = FindNamed(countdownCanvas, "start-text-p2");
            startTextP1Scale = CacheAndHide(startTextP1);
            startTextP2Scale = CacheAndHide(startTextP2);

            for (int number = 1; number <= 3; number++)
            {
                countdownP1[number - 1] = FindNamed(countdownCanvas, $"countdown-p1-{number}");
                countdownP2[number - 1] = FindNamed(countdownCanvas, $"countdown-p2-{number}");
                countdownP1Scales[number - 1] = CacheAndHide(countdownP1[number - 1]);
                countdownP2Scales[number - 1] = CacheAndHide(countdownP2[number - 1]);
            }
        }

        static Vector3 CacheAndHide(Transform element)
        {
            if (element == null) return Vector3.one;
            Vector3 originalScale = element.localScale;
            element.gameObject.SetActive(false);
            return originalScale;
        }

        void BindButtons()
        {
            var back = FindNamed(preparationCanvas, "back-button");
            var backButton = back != null ? back.GetComponent<Button>() : null;
            if (backButton != null) backButton.onClick.AddListener(BackToLevelSelect);

            var next = FindNamed(preparationCanvas, "next-button");
            var nextButton = next != null ? next.GetComponent<Button>() : null;
            if (nextButton != null) nextButton.onClick.AddListener(() => ShowStage(introRevealCanvas));

            // Wire only the transition controls that already exist in the scene.
            BindForwardButton(instrumentRevealCanvas, "next-button", instrumentInfoCanvas);
            BindForwardButton(instrumentInfoCanvas, "button-next", tutorial1Canvas);
            BindForwardButton(tutorial1Canvas, "button-next", tutorial2Canvas);
            BindForwardButton(tutorial2Canvas, "button-next", countdownCanvas);
            BindForwardButton(appreciationCanvas, "next-button", badgeCanvas);
            BindReplayButton(appreciationCanvas);
            BindHomeButton(instrumentRevealCanvas, "button-home");
            BindHomeButton(instrumentInfoCanvas, "button-home");

            // Appreciation's home control may still be named back-button in the scene.
            BindHomeToMainMenu(appreciationCanvas);
            BindToMainMenu(badgeCanvas, "next-button");
            BindHomeToMainMenu(badgeCanvas);
        }

        void BindForwardButton(RectTransform source, string buttonName, RectTransform destination)
        {
            if (source == null || destination == null) return;
            var found = FindNamed(source, buttonName);
            var button = found != null ? found.GetComponent<Button>() : null;
            if (button != null)
            {
                button.onClick.AddListener(() => ShowStage(destination));
            }
        }

        void BindHomeButton(RectTransform source, string buttonName)
        {
            if (source == null) return;
            var found = FindNamed(source, buttonName);
            var button = found != null ? found.GetComponent<Button>() : null;
            if (button != null)
            {
                button.onClick.AddListener(BackToLevelSelect);
            }
        }

        void BindReplayButton(RectTransform source)
        {
            if (source == null) return;
            Transform found = FindNamed(source, "replay-button") ?? FindNamed(source, "replay");
            var button = found != null ? found.GetComponent<Button>() : null;
            if (button != null) button.onClick.AddListener(ReplaySelectedSong);
        }

        void ReplaySelectedSong()
        {
            if (!enabled || isTransitioning || countdownCanvas == null) return;
            var rhythmGame = FindFirstObjectByType<GamelanGame>();
            if (rhythmGame != null) rhythmGame.PreserveSelectedSongForReplay();
            ShowStage(countdownCanvas);
        }

        void BindToMainMenu(RectTransform source, string buttonName)
        {
            if (source == null) return;
            var found = FindNamed(source, buttonName);
            var button = found != null ? found.GetComponent<Button>() : null;
            if (button != null)
            {
                button.onClick.AddListener(ReturnToMainMenu);
            }
        }

        void BindHomeToMainMenu(RectTransform source)
        {
            if (source == null) return;
            Transform found = FindNamed(source, "button-home") ?? FindNamed(source, "home-button") ??
                              FindNamed(source, "home") ?? FindNamed(source, "back-button");
            var button = found != null ? found.GetComponent<Button>() : null;
            if (button != null)
            {
                button.onClick.AddListener(ReturnToMainMenu);
            }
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

        public void ShowIntroReveal()
        {
            ShowStage(introRevealCanvas);
        }

        public void ShowAppreciation()
        {
            ShowStage(appreciationCanvas);
        }

        public void ReturnToLevelSelect()
        {
            if (!enabled || isTransitioning) return;
            StartCoroutine(SlideAwayAndLoad(true));
        }

        public void ReturnToMainMenu()
        {
            if (!enabled || isTransitioning) return;
            StartCoroutine(SlideAwayAndLoad(false));
        }

        public void ShowStage(RectTransform destination)
        {
            if (!enabled || isTransitioning || destination == null || destination == currentStage) return;
            StartCoroutine(SlideToStage(destination));
        }

        public void BackToLevelSelect()
        {
            if (!enabled || isTransitioning) return;
            StartCoroutine(SlideBackToLevelSelect());
        }

        IEnumerator SlideToStage(RectTransform destination)
        {
            int fromIndex = IndexOf(currentStage);
            int toIndex = IndexOf(destination);
            if (fromIndex < 0 || toIndex < 0) yield break;

            isTransitioning = true;
            var source = currentStage;
            var sourceGroup = stageGroups[fromIndex];
            var destinationGroup = stageGroups[toIndex];
            Vector2 sourceHome = stageHomePositions[fromIndex];
            Vector2 destinationHome = stageHomePositions[toIndex];

            if (destination == introRevealCanvas)
                PrepareIntroRevealForSlideIn();
            else if (destination == instrumentRevealCanvas)
                PrepareInstrumentRevealForSlideIn();
            else if (destination == appreciationCanvas)
                PrepareAppreciationForSlideIn();
            else if (destination == badgeCanvas)
                PrepareBadgeForSlideIn();

            destination.gameObject.SetActive(true);
            destination.anchoredPosition = destinationHome + Vector2.right * slideDistance;
            SetGroup(sourceGroup, false);
            SetGroup(destinationGroup, false);

            // Start the authored juicing as soon as the destination canvas
            // begins entering, so it does not wait for the slide to finish.
            if (destination == appreciationCanvas)
                StartCoroutine(PlayAppreciationSequence());
            else if (destination == badgeCanvas)
                StartCoroutine(PlayBadgeSequence());

            float elapsed = 0f;
            while (elapsed < slideDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / slideDuration);
                float eased = EaseSlide(t);
                source.anchoredPosition = Vector2.LerpUnclamped(sourceHome,
                    sourceHome - Vector2.right * slideDistance, eased);
                destination.anchoredPosition = Vector2.LerpUnclamped(
                    destinationHome + Vector2.right * slideDistance, destinationHome, eased);
                yield return null;
            }

            source.anchoredPosition = sourceHome;
            source.gameObject.SetActive(false);
            destination.anchoredPosition = destinationHome;
            SetGroup(destinationGroup, true);
            currentStage = destination;
            isTransitioning = false;
            BackgroundAudio.PlayMusic(GetMusicForStage(destination), destination != appreciationCanvas &&
                destination != badgeCanvas);

            if (destination == introRevealCanvas)
            {
                PlayIntroRevealSequence();
                StartCoroutine(ContinueAfterIntroReveal());
            }
            else if (destination == instrumentRevealCanvas)
                StartCoroutine(PlayInstrumentRevealSequence());
            else if (destination == countdownCanvas)
                StartCoroutine(PlayCountdownSequence());
            else if (destination == gameplayCanvas)
            {
                var rhythmGame = FindFirstObjectByType<GamelanGame>();
                if (rhythmGame != null) rhythmGame.BeginGameplayStage();
            }
        }

        AudioClip GetMusicForStage(RectTransform stage)
        {
            if (stage == introRevealCanvas) return introRevealMusic;
            if (stage == instrumentRevealCanvas) return instrumentRevealMusic;
            if (stage == appreciationCanvas) return appreciationMusic;
            if (stage == badgeCanvas) return badgeMusic;
            return null;
        }

        static float EaseSlide(float t)
        {
            // Ease out from the first frame so the transition does not feel
            // like it pauses before moving, then settle gently at the end.
            float remaining = 1f - t;
            return 1f - remaining * remaining * remaining;
        }

        IEnumerator ContinueAfterIntroReveal()
        {
            yield return new WaitForSecondsRealtime(introRevealDuration);
            if (currentStage == introRevealCanvas && !isTransitioning)
                ShowStage(instrumentRevealCanvas);
        }

        void PlayIntroRevealSequence()
        {
            var animator = GetIntroRevealAnimator();
            if (animator == null) return;

            animator.enabled = true;
            animator.Rebind();
            animator.Play("Intro Reveal Sequence", 0, 0f);
            animator.Update(0f);
        }

        void PrepareIntroRevealForSlideIn()
        {
            var animator = GetIntroRevealAnimator();
            if (animator == null) return;

            animator.enabled = false;
            var clips = animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.animationClips
                : null;
            if (clips != null && clips.Length > 0)
                clips[0].SampleAnimation(animator.gameObject, 0f);
        }

        Animator GetIntroRevealAnimator()
        {
            var introUi = introRevealCanvas != null
                ? introRevealCanvas.Find("Safe Area/Intro Reveal UI")
                : null;
            return introUi != null ? introUi.GetComponent<Animator>() : null;
        }

        void CacheInstrumentRevealElements()
        {
            if (instrumentRevealCanvas == null) return;
            var ui = instrumentRevealCanvas.Find("Safe Area/Instrument Reveal UI");
            if (ui == null) return;

            foreach (Transform element in ui.GetComponentsInChildren<Transform>(true))
            {
                string elementName = element.name.ToLowerInvariant();
                if (elementName == "label") instrumentLabels.Add(element);
                else if (elementName.StartsWith("star-decoration")) instrumentStars.Add(element);
            }

            CacheInstrumentScales(instrumentLabels);
            CacheInstrumentScales(instrumentStars);
        }

        void CacheInstrumentScales(List<Transform> elements)
        {
            foreach (var element in elements)
                if (element != null && !instrumentRevealScales.ContainsKey(element))
                    instrumentRevealScales.Add(element, element.localScale);
        }

        void PrepareInstrumentRevealForSlideIn()
        {
            foreach (var pair in instrumentRevealScales)
                if (pair.Key != null) pair.Key.localScale = pair.Value * 0.65f;
        }

        IEnumerator PlayInstrumentRevealSequence()
        {
            yield return StartCoroutine(PopInstrumentElements(instrumentLabels));
            yield return StartCoroutine(PopInstrumentElements(instrumentStars));
            yield return new WaitForSecondsRealtime(instrumentPostPopDelay);
            if (currentStage == instrumentRevealCanvas && !isTransitioning)
                ShowStage(instrumentInfoCanvas);
        }

        IEnumerator PopInstrumentElements(List<Transform> elements)
        {
            if (elements.Count == 0) yield break;
            float halfDuration = instrumentRevealPopDuration * 0.5f;
            float elapsed = 0f;

            while (elapsed < halfDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                foreach (var element in elements)
                {
                    if (element == null || !instrumentRevealScales.TryGetValue(element, out var scale)) continue;
                    element.localScale = Vector3.LerpUnclamped(scale * 0.65f, scale * 1.16f, t);
                }
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                foreach (var element in elements)
                {
                    if (element == null || !instrumentRevealScales.TryGetValue(element, out var scale)) continue;
                    element.localScale = Vector3.LerpUnclamped(scale * 1.16f, scale, t);
                }
                yield return null;
            }

            foreach (var element in elements)
                if (element != null && instrumentRevealScales.TryGetValue(element, out var scale))
                    element.localScale = scale;
        }

        void CacheAppreciationElements()
        {
            if (appreciationCanvas == null) return;
            var ui = appreciationCanvas.Find("Safe Area/Appreciation UI");
            if (ui == null) ui = appreciationCanvas;

            appreciationBackground = FindRect(ui, "background");
            appreciationSeparator = FindRect(ui, "separator");
            mascotP1 = FindRect(ui, "Mascot-p1");
            mascotP2 = FindRect(ui, "Mascot-p2");
            sangarP1 = FindRect(ui, "sangar-p1");
            sangarP2 = FindRect(ui, "sangar-p2");
            appreciateP1 = FindRect(ui, "appreciate-p1");
            appreciateP2 = FindRect(ui, "appreciate-p2");
            nextButton = FindRect(ui, "next-button");
            backButton = FindRect(ui, "back-button");
            replayButton = FindRect(ui, "replay-button");
            if (replayButton == null) replayButton = FindRect(ui, "replay");

            CacheAppreciationRect(appreciationBackground);
            CacheAppreciationRect(appreciationSeparator);
            CacheAppreciationRect(mascotP1);
            CacheAppreciationRect(mascotP2);
            CacheAppreciationRect(sangarP1);
            CacheAppreciationRect(sangarP2);
            CacheAppreciationRect(appreciateP1);
            CacheAppreciationRect(appreciateP2);
            CacheAppreciationRect(nextButton);
            CacheAppreciationRect(backButton);
            CacheAppreciationRect(replayButton);
        }

        static RectTransform FindRect(Transform root, string objectName)
        {
            var found = FindNamed(root, objectName);
            return found as RectTransform;
        }

        void CacheAppreciationRect(RectTransform rect)
        {
            if (rect == null || appreciationPositions.ContainsKey(rect)) return;
            appreciationPositions.Add(rect, rect.anchoredPosition);
            appreciationScales.Add(rect, rect.localScale);
            appreciationPivots.Add(rect, rect.pivot);
        }

        void PrepareAppreciationForSlideIn()
        {
            SetActive(appreciationBackground, true);
            SetActive(appreciationSeparator, false);
            SetActive(mascotP1, false);
            SetActive(mascotP2, false);
            SetActive(sangarP1, false);
            SetActive(sangarP2, false);
            SetActive(appreciateP1, false);
            SetActive(appreciateP2, false);
            SetAppreciationScale(appreciationBackground, 0.04f);
            SetAppreciationScale(appreciationSeparator, 1f);
            SetAppreciationScale(mascotP1, 1f);
            SetAppreciationScale(mascotP2, 1f);
            SetAppreciationScale(sangarP1, 1f);
            SetAppreciationScale(sangarP2, 1f);
            SetAppreciationScale(appreciateP1, 0.62f);
            SetAppreciationScale(appreciateP2, 0.62f);
            SetAppreciationScale(nextButton, 0.62f);
            SetAppreciationScale(backButton, 0.62f);
            SetAppreciationScale(replayButton, 0.62f);

            SetAppreciationPosition(appreciationSeparator,
                GetAppreciationPosition(appreciationSeparator) - Vector2.right * ParentWidth(appreciationSeparator));
            SetAppreciationPosition(mascotP1,
                GetAppreciationPosition(mascotP1) - Vector2.up * ParentHeight(mascotP1));
            SetAppreciationPosition(mascotP2,
                GetAppreciationPosition(mascotP2) + Vector2.up * ParentHeight(mascotP2));
            PrepareSangarFromLowerLeft(sangarP1);
            PrepareSangarFromLowerLeft(sangarP2);
            SetAppreciationPosition(appreciateP1,
                GetAppreciationPosition(appreciateP1) - Vector2.right * ParentWidth(appreciateP1));
            SetAppreciationPosition(appreciateP2,
                GetAppreciationPosition(appreciateP2) - Vector2.right * ParentWidth(appreciateP2));

            SetActive(nextButton, false);
            SetActive(backButton, false);
            SetActive(replayButton, false);
        }

        void PrepareSangarFromLowerLeft(RectTransform rect)
        {
            if (rect == null || !appreciationPositions.ContainsKey(rect)) return;
            Vector2 originalPivot = appreciationPivots[rect];
            Vector2 pivotLeft = new Vector2(0f, originalPivot.y);
            Vector2 adjustedPosition = appreciationPositions[rect] +
                Vector2.right * ((originalPivot.x - pivotLeft.x) * rect.rect.width);
            rect.pivot = pivotLeft;
            rect.anchoredPosition = adjustedPosition - new Vector2(ParentWidth(rect) * 0.14f,
                ParentHeight(rect) * 0.14f);
            var scale = appreciationScales[rect];
            rect.localScale = new Vector3(scale.x * 0.015f, scale.y, scale.z);
        }

        void SetAppreciationScale(RectTransform rect, float multiplier)
        {
            if (rect != null && appreciationScales.TryGetValue(rect, out var scale))
                rect.localScale = scale * multiplier;
        }

        void SetAppreciationPosition(RectTransform rect, Vector2 position)
        {
            if (rect != null) rect.anchoredPosition = position;
        }

        Vector2 GetAppreciationPosition(RectTransform rect)
        {
            return rect != null && appreciationPositions.TryGetValue(rect, out var position)
                ? position : Vector2.zero;
        }

        static float ParentWidth(RectTransform rect)
        {
            var parent = rect != null ? rect.parent as RectTransform : null;
            return parent != null ? parent.rect.width : Screen.width;
        }

        static float ParentHeight(RectTransform rect)
        {
            var parent = rect != null ? rect.parent as RectTransform : null;
            return parent != null ? parent.rect.height : Screen.height;
        }

        IEnumerator PlayAppreciationSequence()
        {
            yield return StartCoroutine(AnimateAppreciationRect(appreciationBackground,
                GetAppreciationPosition(appreciationBackground), GetAppreciationScale(appreciationBackground),
                appreciationJuiceDuration, false, null, null,
                GetAppreciationScale(appreciationBackground) * 1.06f));

            SetActive(appreciationSeparator, true);
            yield return StartCoroutine(AnimateAppreciationRect(appreciationSeparator,
                GetAppreciationPosition(appreciationSeparator), GetAppreciationScale(appreciationSeparator),
                appreciationJuiceDuration, true));

            SetActive(mascotP1, true);
            SetActive(mascotP2, true);
            yield return StartCoroutine(AnimateAppreciationPair(mascotP1,
                GetAppreciationPosition(mascotP1), GetAppreciationScale(mascotP1),
                mascotP2, GetAppreciationPosition(mascotP2), GetAppreciationScale(mascotP2), true));

            SetActive(sangarP1, true);
            SetActive(sangarP2, true);
            yield return StartCoroutine(AnimateSangarPair());

            SetActive(appreciateP1, true);
            SetActive(appreciateP2, true);
            yield return StartCoroutine(AnimateAppreciationPair(appreciateP1,
                GetAppreciationPosition(appreciateP1), GetAppreciationScale(appreciateP1),
                appreciateP2, GetAppreciationPosition(appreciateP2), GetAppreciationScale(appreciateP2)));

            SetActive(nextButton, true);
            SetActive(backButton, true);
            SetActive(replayButton, true);
            yield return StartCoroutine(AnimateAppreciationButtons(nextButton,
                GetAppreciationPosition(nextButton), GetAppreciationScale(nextButton),
                backButton, GetAppreciationPosition(backButton), GetAppreciationScale(backButton),
                replayButton, GetAppreciationPosition(replayButton), GetAppreciationScale(replayButton)));
        }

        Vector3 GetAppreciationScale(RectTransform rect)
        {
            return rect != null && appreciationScales.TryGetValue(rect, out var scale) ? scale : Vector3.one;
        }

        IEnumerator AnimateAppreciationPair(RectTransform first, Vector2 firstTarget, Vector3 firstScale,
            RectTransform second, Vector2 secondTarget, Vector3 secondScale, bool slideOnly = false)
        {
            if (first != null)
                StartCoroutine(AnimateAppreciationRect(first, firstTarget, firstScale, appreciationJuiceDuration, slideOnly));
            if (second != null)
                StartCoroutine(AnimateAppreciationRect(second, secondTarget, secondScale, appreciationJuiceDuration, slideOnly));
            yield return new WaitForSecondsRealtime(appreciationJuiceDuration + 0.03f);
        }

        IEnumerator AnimateAppreciationButtons(RectTransform first, Vector2 firstTarget, Vector3 firstScale,
            RectTransform second, Vector2 secondTarget, Vector3 secondScale,
            RectTransform third, Vector2 thirdTarget, Vector3 thirdScale)
        {
            if (first != null)
                StartCoroutine(AnimateAppreciationRect(first, firstTarget, firstScale, appreciationJuiceDuration));
            if (second != null)
                StartCoroutine(AnimateAppreciationRect(second, secondTarget, secondScale, appreciationJuiceDuration));
            if (third != null)
                StartCoroutine(AnimateAppreciationRect(third, thirdTarget, thirdScale, appreciationJuiceDuration));
            yield return new WaitForSecondsRealtime(appreciationJuiceDuration + 0.03f);
        }

        IEnumerator AnimateSangarPair()
        {
            StartCoroutine(AnimateSangar(sangarP1));
            StartCoroutine(AnimateSangar(sangarP2));
            yield return new WaitForSecondsRealtime(appreciationJuiceDuration + 0.03f);
            RestoreSangarPivot(sangarP1);
            RestoreSangarPivot(sangarP2);
        }

        IEnumerator AnimateSangar(RectTransform rect)
        {
            if (rect == null || !appreciationPositions.ContainsKey(rect)) yield break;
            Vector2 originalPivot = appreciationPivots[rect];
            Vector2 targetPosition = appreciationPositions[rect] +
                Vector2.right * ((originalPivot.x - rect.pivot.x) * rect.rect.width);
            Vector2 startPosition = targetPosition - new Vector2(ParentWidth(rect) * 0.14f,
                ParentHeight(rect) * 0.14f);
            Vector3 targetScale = appreciationScales[rect];
            Vector3 startScale = new Vector3(targetScale.x * 0.015f, targetScale.y, targetScale.z);
            Vector3 overshootScale = new Vector3(targetScale.x * 1.12f, targetScale.y, targetScale.z);
            yield return StartCoroutine(AnimateAppreciationRect(rect, targetPosition, targetScale,
                appreciationJuiceDuration, false, startPosition, startScale, overshootScale));
        }

        void RestoreSangarPivot(RectTransform rect)
        {
            if (rect == null || !appreciationPositions.ContainsKey(rect)) return;
            rect.localScale = appreciationScales[rect];
            rect.pivot = appreciationPivots[rect];
            rect.anchoredPosition = appreciationPositions[rect];
        }

        IEnumerator AnimateAppreciationRect(RectTransform rect, Vector2 targetPosition, Vector3 targetScale,
            float duration, bool slideOnly = false, Vector2? customStartPosition = null,
            Vector3? customStartScale = null, Vector3? customOvershootScale = null)
        {
            if (rect == null) yield break;
            Vector2 startPosition = customStartPosition ?? rect.anchoredPosition;
            Vector3 startScale = customStartScale ?? rect.localScale;
            Vector3 overshootScale = customOvershootScale ?? targetScale * 1.12f;
            float elapsed = 0f;
            float half = Mathf.Max(0.001f, duration * 0.5f);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float positionT = 1f - Mathf.Pow(1f - t, 3f);
                rect.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, positionT);
                if (!slideOnly)
                {
                    if (t < 0.5f)
                        rect.localScale = Vector3.LerpUnclamped(startScale, overshootScale, Mathf.Clamp01(elapsed / half));
                    else
                        rect.localScale = Vector3.LerpUnclamped(overshootScale, targetScale, Mathf.Clamp01((elapsed - half) / half));
                }
                yield return null;
            }
            rect.anchoredPosition = targetPosition;
            if (!slideOnly) rect.localScale = targetScale;
        }

        void CacheBadgeElements()
        {
            if (badgeCanvas == null) return;
            var ui = badgeCanvas.Find("Safe Area/Badge UI");
            if (ui == null) ui = badgeCanvas;

            badgeBackground = FindRect(ui, "background");
            badgeSeparator = FindRect(ui, "separator");
            badgeP1Group = FindRect(ui, "Badges-p1");
            badgeP2Group = FindRect(ui, "Badges-p2");
            badgeSunburstP1 = FindDirectRect(badgeP1Group, "sunburst");
            badgeSunburstP2 = FindDirectRect(badgeP2Group, "sunburst");
            badgeImageP1 = FindDirectRect(badgeP1Group, "Badges-p1");
            badgeImageP2 = FindDirectRect(badgeP2Group, "Badges-p2");
            badgeLabelP1 = FindDirectRect(badgeP1Group, "Label-p1");
            badgeLabelP2 = FindDirectRect(badgeP2Group, "Label-p2");
            badgeNextButton = FindRect(ui, "next-button");
            badgeBackButton = FindRect(ui, "back-button");

            CacheBadgeRect(badgeBackground);
            CacheBadgeRect(badgeSeparator);
            CacheBadgeRect(badgeImageP1);
            CacheBadgeRect(badgeImageP2);
            CacheBadgeRect(badgeLabelP1);
            CacheBadgeRect(badgeLabelP2);
            CacheBadgeRect(badgeNextButton);
            CacheBadgeRect(badgeBackButton);
        }

        static RectTransform FindDirectRect(Transform parent, string childName)
        {
            if (parent == null) return null;
            var child = parent.Find(childName);
            return child as RectTransform;
        }

        void CacheBadgeRect(RectTransform rect)
        {
            if (rect == null || badgePositions.ContainsKey(rect)) return;
            badgePositions.Add(rect, rect.anchoredPosition);
            badgeScales.Add(rect, rect.localScale);
        }

        Vector2 GetBadgePosition(RectTransform rect)
        {
            return rect != null && badgePositions.TryGetValue(rect, out var position) ? position : Vector2.zero;
        }

        Vector3 GetBadgeScale(RectTransform rect)
        {
            return rect != null && badgeScales.TryGetValue(rect, out var scale) ? scale : Vector3.one;
        }

        void PrepareBadgeForSlideIn()
        {
            SetActive(badgeBackground, true);
            SetActive(badgeSeparator, false);
            SetActive(badgeImageP1, false);
            SetActive(badgeImageP2, false);
            SetActive(badgeLabelP1, false);
            SetActive(badgeLabelP2, false);
            SetBadgeScale(badgeBackground, 0.04f);
            SetBadgePosition(badgeSeparator,
                GetBadgePosition(badgeSeparator) + Vector2.up * ParentHeight(badgeSeparator));
            SetBadgeScale(badgeImageP1, 0.62f);
            SetBadgeScale(badgeImageP2, 0.62f);
            SetBadgePosition(badgeLabelP1,
                GetBadgePosition(badgeLabelP1) + Vector2.up * ParentHeight(badgeLabelP1));
            SetBadgePosition(badgeLabelP2,
                GetBadgePosition(badgeLabelP2) + Vector2.up * ParentHeight(badgeLabelP2));
            SetBadgeScale(badgeNextButton, 0.62f);
            SetBadgeScale(badgeBackButton, 0.62f);

            SetActive(badgeSunburstP1, false);
            SetActive(badgeSunburstP2, false);
            SetActive(badgeNextButton, false);
            SetActive(badgeBackButton, false);
        }

        void SetBadgeScale(RectTransform rect, float multiplier)
        {
            if (rect != null) rect.localScale = GetBadgeScale(rect) * multiplier;
        }

        void SetBadgePosition(RectTransform rect, Vector2 position)
        {
            if (rect != null) rect.anchoredPosition = position;
        }

        IEnumerator PlayBadgeSequence()
        {
            if (badgeBackground != null)
                yield return StartCoroutine(AnimateAppreciationRect(badgeBackground,
                    GetBadgePosition(badgeBackground), GetBadgeScale(badgeBackground), badgeJuiceDuration,
                    false, null, null, GetBadgeScale(badgeBackground) * 1.06f));

            SetActive(badgeSeparator, true);
            if (badgeSeparator != null)
                yield return StartCoroutine(AnimateAppreciationRect(badgeSeparator,
                    GetBadgePosition(badgeSeparator), GetBadgeScale(badgeSeparator), badgeJuiceDuration, true));

            if (badgeSunburstP1 != null) badgeSunburstP1.gameObject.SetActive(true);
            if (badgeSunburstP2 != null) badgeSunburstP2.gameObject.SetActive(true);

            SetActive(badgeLabelP1, true);
            SetActive(badgeLabelP2, true);
            yield return StartCoroutine(AnimateBadgePair(badgeLabelP1, GetBadgePosition(badgeLabelP1),
                GetBadgeScale(badgeLabelP1), badgeLabelP2, GetBadgePosition(badgeLabelP2),
                GetBadgeScale(badgeLabelP2), true));

            SetActive(badgeImageP2, true);
            SetActive(badgeImageP1, true);
            yield return StartCoroutine(AnimateBadgePair(badgeImageP2, GetBadgePosition(badgeImageP2),
                GetBadgeScale(badgeImageP2), badgeImageP1, GetBadgePosition(badgeImageP1),
                GetBadgeScale(badgeImageP1)));

            SetActive(badgeNextButton, true);
            SetActive(badgeBackButton, true);
            yield return StartCoroutine(AnimateBadgePair(badgeNextButton, GetBadgePosition(badgeNextButton),
                GetBadgeScale(badgeNextButton), badgeBackButton, GetBadgePosition(badgeBackButton),
                GetBadgeScale(badgeBackButton)));
        }

        IEnumerator AnimateBadgePair(RectTransform first, Vector2 firstPosition, Vector3 firstScale,
            RectTransform second, Vector2 secondPosition, Vector3 secondScale, bool slideOnly = false)
        {
            if (first != null)
                StartCoroutine(AnimateAppreciationRect(first, firstPosition, firstScale,
                    badgeJuiceDuration, slideOnly));
            if (second != null)
                StartCoroutine(AnimateAppreciationRect(second, secondPosition, secondScale,
                    badgeJuiceDuration, slideOnly));
            yield return new WaitForSecondsRealtime(badgeJuiceDuration + 0.03f);
        }

        static void SetActive(RectTransform rect, bool active)
        {
            if (rect != null && rect.gameObject.activeSelf != active)
                rect.gameObject.SetActive(active);
        }

        IEnumerator PlayCountdownSequence()
        {
            yield return new WaitForSecondsRealtime(countdownStartDelay);
            BackgroundAudio.PlayOneShot(countdownSfx, countdownSfxVolume);

            for (int number = 1; number <= 3; number++)
            {
                int index = number - 1;
                yield return StartCoroutine(PopCountdownPair(
                    countdownP1[index], countdownP1Scales[index],
                    countdownP2[index], countdownP2Scales[index]));
            }

            yield return StartCoroutine(PopCountdownPair(startTextP1, startTextP1Scale,
                startTextP2, startTextP2Scale));

            if (currentStage == countdownCanvas && !isTransitioning && gameplayCanvas != null)
                ShowStage(gameplayCanvas);
            else if (gameplayCanvas == null)
                Debug.LogWarning("Countdown finished, but no Gameplay Canvas or Gameplay HUD Canvas exists yet.", this);
        }

        IEnumerator PopCountdownPair(Transform first, Vector3 firstScale, Transform second, Vector3 secondScale)
        {
            if (first != null) StartCoroutine(PopElement(first, firstScale));
            if (second != null) StartCoroutine(PopElement(second, secondScale));
            yield return new WaitForSecondsRealtime(countdownPopDuration + countdownHoldDuration);
            HideElement(first);
            HideElement(second);
            const float beatDuration = 1f;
            float remainingBeat = beatDuration - countdownPopDuration - countdownHoldDuration;
            if (remainingBeat > 0f) yield return new WaitForSecondsRealtime(remainingBeat);
        }

        IEnumerator PopAndHold(Transform element, Vector3 originalScale)
        {
            if (element == null) yield break;
            yield return StartCoroutine(PopElement(element, originalScale));
            yield return new WaitForSecondsRealtime(countdownHoldDuration);
            HideElement(element);
        }

        IEnumerator PopElement(Transform element, Vector3 originalScale)
        {
            if (element == null) yield break;
            element.gameObject.SetActive(true);
            float halfDuration = countdownPopDuration * 0.5f;
            float elapsed = 0f;
            Vector3 startScale = originalScale * 0.65f;
            Vector3 overshootScale = originalScale * countdownPopScale;
            element.localScale = startScale;
            while (elapsed < halfDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                element.localScale = Vector3.LerpUnclamped(startScale, overshootScale,
                    Mathf.Clamp01(elapsed / halfDuration));
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                element.localScale = Vector3.LerpUnclamped(overshootScale, originalScale,
                    Mathf.Clamp01(elapsed / halfDuration));
                yield return null;
            }
            element.localScale = originalScale;
        }

        static void HideElement(Transform element)
        {
            if (element != null) element.gameObject.SetActive(false);
        }

        IEnumerator SlidePreparationIn()
        {
            isTransitioning = true;
            preparationCanvas.gameObject.SetActive(true);
            preparationCanvas.anchoredPosition = preparationHomePosition + Vector2.right * slideDistance;
            SetGroup(preparationGroup, true);

            float elapsed = 0f;
            while (elapsed < slideDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / slideDuration);
                float eased = EaseSlide(t);
                preparationCanvas.anchoredPosition = Vector2.LerpUnclamped(
                    preparationHomePosition + Vector2.right * slideDistance,
                    preparationHomePosition, eased);
                yield return null;
            }

            preparationCanvas.anchoredPosition = preparationHomePosition;
            isTransitioning = false;
        }

        IEnumerator SlideBackToLevelSelect()
        {
            yield return SlideAwayAndLoad(true);
        }

        IEnumerator SlideAwayAndLoad(bool openLevelSelect)
        {
            int index = IndexOf(currentStage);
            if (index < 0) yield break;

            isTransitioning = true;
            SetGroup(stageGroups[index], false);
            Vector2 home = stageHomePositions[index];
            float elapsed = 0f;
            while (elapsed < slideDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / slideDuration);
                float eased = EaseSlide(t);
                currentStage.anchoredPosition = Vector2.LerpUnclamped(
                    home, home - Vector2.right * slideDistance, eased);
                yield return null;
            }

            currentStage.anchoredPosition = home - Vector2.right * slideDistance;
            if (openLevelSelect) LevelSelectTransition.OpenLevelSelectAfterSceneLoad();
            SceneManager.LoadScene(mainMenuSceneName);
        }

        static void SetGroup(CanvasGroup group, bool interactable)
        {
            if (group == null) return;
            group.alpha = 1f;
            group.interactable = interactable;
            group.blocksRaycasts = interactable;
        }
    }
}
