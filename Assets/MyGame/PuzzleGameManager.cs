namespace FpsHorrorKit
{
    using System.Collections;
    using System.Collections.Generic;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.UI;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;
    using UnityEngine.Video;

    /// <summary>
    /// Controls the puzzle flow: start screen, hint messages, power cut / restore, and end screen.
    /// The whole UI is built in code, so nothing has to be set up in the scene.
    /// If no instance exists in the scene, one is created automatically when a scene with an FpsController loads.
    /// </summary>
    public class PuzzleGameManager : MonoBehaviour
    {
        public static PuzzleGameManager Instance { get; private set; }

        [Header("Start Screen")]
        [SerializeField] private string gameTitle = "迷霧莊園";
        [SerializeField] private string gameTitleEnglish = "MANOR  OF  MIST";
        [TextArea(2, 4)]
        [SerializeField] private string startStory = "濃霧吞沒了整座莊園，大門在你身後無聲地鎖上了。\n燈光忽明忽暗……這裡似乎藏著不為人知的秘密。";

        [Header("Intro (shown after pressing start)")]
        [TextArea(2, 4)]
        [SerializeField] private string introLine1 = StoryText.IntroLine1;
        [TextArea(2, 4)]
        [SerializeField] private string introLine2 = StoryText.IntroLine2;

        [Header("End Screen")]
        [SerializeField] private string endTitle = StoryText.EndTitle;
        [TextArea(2, 4)]
        [SerializeField] private string endStory = StoryText.EndStory;

        [Header("Health")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float shockDamage = 25f;
        private float health;

        [Header("Time Limit")]
        [SerializeField] private float timeLimitSeconds = 15f * 60f;
        private float timeLeft;
        private bool timerRunning;

        [Header("Game Over")]
        [SerializeField] private string deathTitle = "你倒下了";
        [SerializeField] private string deathStory = "電流貫穿了你的身體，眼前逐漸變得一片漆黑……";
        [SerializeField] private string timeUpTitle = "時間到了";
        [SerializeField] private string timeUpStory = StoryText.TimeUpStory;

        [Header("Music")]
        [SerializeField] private float bgmVolume = 0.45f;
        private AudioSource bgmSource;

        [Header("Hints")]
        [SerializeField] private string[] powerRestoredHints = StoryText.PowerRestoredHints;
        [SerializeField] private string exitNotReadyHint = StoryText.ExitLockedHint;
        [SerializeField] private float hintDuration = 1.8f;
        [SerializeField] private float typeSpeed = 0.035f;
        private const float HintFade = 0.22f;

        [Header("Interact Text")]
        [Tooltip("Size multiplier for the item usage text (e.g. \"Take lantern [E]\").")]
        [SerializeField] private float interactTextScale = 1.6f;

        [Header("Power Settings")]
        [Tooltip("Lights that should never be turned off by the power cut (optional).")]
        [SerializeField] private List<Light> keepOnLights = new List<Light>();

        public bool IsPowerOut { get; private set; }
        public bool IsPowerRestored { get; private set; }
        public bool IsGameOver { get; private set; }
        public float Health => health;

        /// <summary>True while hints are still playing: the next item can only be picked up after them.</summary>
        public static bool PickupBlocked => Instance != null && (Instance.hintRoutine != null || Instance.hintQueue.Count > 0);
        public const string WaitForHintText = "（請先看完提示……）";

        public bool IsInventoryOpen => inventoryOpen;

        /// <summary>True while the player is inspecting an object, reading a letter, or has a window open.</summary>
        public bool IsPlayerBusy => player != null && player.isInteracting;

        /// <summary>True for a few frames after a window closed (so the closing key does not open something else).</summary>
        public bool RecentlyClosedMenu => Time.frameCount - lastMenuOpenFrame < 4;
        private int lastMenuOpenFrame = -100;

        // ---------- Objective (top left, under the timer) ----------

        private Text objectiveText;
        private Text closeHintText;
        private string currentObjective = "";
        private float objectiveChangedTime = -10f;

        /// <summary>Sets the current goal shown under the timer.</summary>
        public static void SetObjective(string objective)
        {
            if (Instance == null || string.IsNullOrEmpty(objective) || Instance.currentObjective == objective) return;
            Instance.currentObjective = objective;
            Instance.objectiveChangedTime = Time.unscaledTime;
            if (Instance.objectiveText != null) Instance.objectiveText.text = "◆ 目標：" + objective;
        }

        private void UpdateObjectiveAndCloseHint()
        {
            if (objectiveText != null)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - objectiveChangedTime) / 2f);
                float pulse = k < 1f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f) : 1f;
                objectiveText.color = Color.Lerp(new Color(0.95f, 0.35f, 0.25f, pulse), PaleText, k);
            }
            if (closeHintText != null)
                closeHintText.enabled = IsPlayerBusy && !IsMenuOpen && !inventoryOpen && !IsGameOver;
        }

        public bool IsMenuOpen =>
            (videoPanel != null && videoPanel.activeSelf) ||
            (failPanel != null && failPanel.activeSelf) ||
            (startPanel != null && startPanel.activeSelf) ||
            (introPanel != null && introPanel.activeSelf) ||
            (keypadPanel != null && keypadPanel.activeSelf) ||
            (documentPanel != null && documentPanel.activeSelf) ||
            (guidePanel != null && guidePanel.activeSelf) ||
            (endPanel != null && endPanel.activeSelf) ||
            (pausePanel != null && pausePanel.activeSelf);

        private static readonly Color BloodRed = new Color(0.62f, 0.07f, 0.07f);
        private static readonly Color PaleText = new Color(0.78f, 0.76f, 0.72f);
        private static readonly Color MistGrey = new Color(0.55f, 0.57f, 0.6f);

        private readonly List<Light> cutLights = new List<Light>();
        private readonly Queue<string> hintQueue = new Queue<string>();

        private Font bodyFont;
        private Font titleFont;
        private GameObject startPanel;
        private GameObject endPanel;
        private GameObject introPanel;
        private Text introText1;
        private Text introText2;
        private Text introContinueText;
        private bool introReady;
        private GameObject keypadPanel;
        private Text keypadDisplay;
        private string keypadCode = "";
        private SafeBox activeSafe;
        private Coroutine keypadFlash;
        private RectTransform keypadFrame;

        // Intro video
        private GameObject videoPanel;
        private RawImage videoImage;
        private VideoPlayer videoPlayer;

        // Inventory (I key)
        private bool inventoryOpen;

        // Book pages (controls guide + map)
        private GameObject guidePage1, guidePage2;
        private Text guidePageLabel;
        private int guidePage;
        private RectTransform[] mapPanels = new RectTransform[3];
        private RectTransform playerDot;
        private Text playerDotLabel;

        // Turn-by-turn guidance
        private Text navText;
        private string navTitle;
        private Vector3 navTarget;
        private int navTargetFloor = -1;
        private System.Func<bool> navDone;
        private Transform playerTransform;

        // HUD
        private GameObject hud;
        private RectTransform healthFill;
        private Text healthValue;
        private Text timerText;
        private Image damageFlash;

        // Game over (fail)
        private GameObject failPanel;
        private Text failTitleText;
        private Text failStoryText;

        // Shock effect
        private Image shockFlash;
        private AudioSource sfxSource;
        private AudioClip zapClip;

        // Blackout after the safe
        private GameObject centerPrompt;
        private Text centerPromptText;
        private bool waitingForLantern;
        private bool waitingForLanternLight;
        private bool lanternPickedUp;

        // Document reader (diary)
        private GameObject documentPanel;
        private Text documentTitle;
        private Text documentBody;
        private int documentOpenedFrame;

        // Controls guide (the book)
        private GameObject guidePanel;
        private int guideOpenedFrame;
        private int guideClosedFrame = -100;

        private static readonly string[] ControlLines =
        {
            "W A S D　　移動",
            "滑鼠　　　　轉動視角",
            "Shift　　　 奔跑",
            "空白鍵　　　跳躍",
            "E　　　　　 互動、拾取物品、使用鑰匙",
            "按住左鍵拖曳　推開 / 拉上房門",
            "Q　　　　　 離開躲藏處、結束檢視",
            "I　　　　　 開啟 / 關閉物品欄（點物品可使用或閱讀）",
            "1　　　　　 拿出 / 收起煤油燈",
            "F　　　　　 點亮 / 熄滅煤油燈（拿著書時：打開書）",
            "2　　　　　 拿出 / 收起書",
            "數字鍵＋Enter　輸入保險箱密碼",
            "Esc　　　　 關閉視窗",
        };
        private CanvasGroup hintGroup;
        private Text hintText;
        private Text startTitleText;
        private Text endTitleText;
        private RectTransform[] fogLayers;
        private Coroutine hintRoutine;

        private FpsController player;
        private FpsAssetsInputs playerInput;

        // ---------- Auto creation ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            CreateIfNeeded();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CreateIfNeeded();
        }

        private static void CreateIfNeeded()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PuzzleGameManager>() != null) return;
            if (FindAnyObjectByType<FpsController>() == null) return; // Only in the game scene
            new GameObject("PuzzleGameManager").AddComponent<PuzzleGameManager>();
        }

        // ---------- Unity events ----------

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            bodyFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Arial" }, 48);
            titleFont = Font.CreateDynamicFontFromOSFont(
                new[] { "DFKai-SB", "BiauKai", "PMingLiU", "MingLiU", "Microsoft JhengHei", "Times New Roman" }, 96);

            BuildUI();
            bgmSource = SuspenseAmbience.Create(gameObject, bgmVolume);
        }

        private void Start()
        {
            player = FindAnyObjectByType<FpsController>();
            playerInput = FindAnyObjectByType<FpsAssetsInputs>();
            SetUpInteractTexts();
            ManorSetup.Run();
            SetUpBreakerLock();
            ShowStartScreen();
        }

        private void Update()
        {
            CheckLanternLight();
            UpdateTimer();
            HandlePauseKey();
            HandleInventoryKey();
            UpdateNavigation();
            UpdateObjectiveAndCloseHint();
            if (guidePanel != null && guidePanel.activeSelf && guidePage == 1) UpdatePlayerDot();
            if (!IsMenuOpen) return;

            // Keep the mouse free while a menu is open (the player script tries to lock it again).
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            AnimateMenu();
            HandleMenuKeyboard();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        // ---------- Public API ----------

        /// <summary>Shows one or more hints, one after another.</summary>
        public static void Hint(params string[] messages)
        {
            if (Instance != null) Instance.ShowHints(messages);
        }

        public void ShowHint(string message)
        {
            ShowHints(message);
        }

        public void ShowHints(params string[] messages)
        {
            if (messages == null) return;
            foreach (string m in messages)
            {
                if (!string.IsNullOrEmpty(m)) hintQueue.Enqueue(m);
            }
            if (hintRoutine == null && hintQueue.Count > 0)
            {
                hintRoutine = StartCoroutine(HintQueueRoutine());
            }
        }

        [Header("Safe Blackout")]
        [SerializeField] private string blackoutHint = "跳電了？";
        [SerializeField] private string noLanternHint = "好暗……得找個能照明的東西";
        [SerializeField] private string lightOnPrompt = "按 1、F 鍵開燈";
        [SerializeField] private string lightOnSubPrompt = "按 1 拿出煤油燈，再按 F 點亮";
        [SerializeField] private string afterLightHint = StoryText.AfterLightHint;

        [Header("Safe Shock")]
        [SerializeField] private string shockHint = "好痛！被保險箱的電子鎖電到了……";

        [Header("Main Breaker")]
        [Tooltip("Name of the main breaker switch in the basement power box.")]
        [SerializeField] private string mainBreakerName = "Toggle_Switch_Main";
        [SerializeField] private string mainBreakerText = "按 [E] 打開總電源";

        private ITOLightSwitch mainBreaker;
        private float lastBreakerHint = -10f;
        private bool breakerLockActive; // only after the blackout has flipped the breaker off

        // During the blackout the breaker box is locked until the key from the locked room is found
        private void SetUpBreakerLock()
        {
            ITOLightSwitch.LockedText = StoryText.BreakerLockedText;
            ITOLightSwitch.IsLockedCheck = sw => breakerLockActive && IsPowerOut && !StoryContent.HasBreakerKey && sw.name == mainBreakerName;
            ITOLightSwitch.LockedInteract = sw =>
            {
                if (Time.unscaledTime - lastBreakerHint < 4f || PickupBlocked) return;
                lastBreakerHint = Time.unscaledTime;
                ShowHints(StoryText.BreakerLockedHints);
            };
        }

        /// <summary>
        /// Blackout: flips the main breaker in the basement power box off,
        /// and turns off any other house light that is not wired to it.
        /// </summary>
        public void CutPower()
        {
            if (IsPowerOut || IsPowerRestored) return;
            IsPowerOut = true;
            breakerLockActive = false; // let the blackout itself flip the breaker
            cutLights.Clear();

            mainBreaker = FindMainBreaker();
            if (mainBreaker != null)
            {
                if (mainBreaker._light.activeSelf) mainBreaker.Interact(); // flip it off
                mainBreaker.SetInteractText(mainBreakerText);
            }
            else
            {
                Debug.LogWarning("PuzzleGameManager: main breaker '" + mainBreakerName + "' not found.");
            }

            foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (!light.enabled || !light.gameObject.activeInHierarchy) continue;
                if (light.type == LightType.Directional) continue;
                if (keepOnLights.Contains(light)) continue;
                if (IsPlayerLight(light)) continue;
                if (light.GetComponent<CandleFlicker>() != null || light.GetComponent<ItemGlint>() != null) continue; // candles and item glints stay
                if (mainBreaker != null && light.transform.IsChildOf(mainBreaker._light.transform)) continue;

                light.enabled = false;
                cutLights.Add(light);
            }
            breakerLockActive = true;
        }

        /// <summary>Called by every light switch after it is flipped.</summary>
        public void OnLightSwitchToggled(ITOLightSwitch lightSwitch)
        {
            if (!IsPowerOut) return;
            if (lightSwitch != mainBreaker) return;
            if (lightSwitch._light.activeSelf) RestorePower();
        }

        private ITOLightSwitch FindMainBreaker()
        {
            foreach (ITOLightSwitch sw in FindObjectsByType<ITOLightSwitch>(FindObjectsInactive.Include))
            {
                if (sw.name == mainBreakerName && sw._light != null) return sw;
            }
            return null;
        }

        /// <summary>Turns the house lights back on and unlocks the front door.</summary>
        public void RestorePower()
        {
            if (!IsPowerOut) return;
            IsPowerOut = false;
            IsPowerRestored = true;

            if (mainBreaker != null)
            {
                if (!mainBreaker._light.activeSelf) mainBreaker._light.SetActive(true);
                mainBreaker.SetInteractText(null);
            }
            foreach (Light light in cutLights)
            {
                if (light != null) light.enabled = true;
            }
            cutLights.Clear();
            ShowHints(powerRestoredHints);
            StartCoroutine(PlayUnlockWithHint());
            StoryContent.OnPowerRestored();
            StartGuidance("前往一樓大門", FrontDoorInside, 1, () => Vector3.Distance(PlayerFeet(), FrontDoorInside) < 1.8f);
        }

        // The second restore hint ("好像有解鎖的聲音!") comes after the first one finishes
        private IEnumerator PlayUnlockWithHint()
        {
            const float fade = HintFade;
            string first = powerRestoredHints.Length > 0 ? powerRestoredHints[0] : "";
            yield return new WaitForSecondsRealtime(fade + first.Length * typeSpeed + ReadTime(first) + fade + 0.15f);
            DoorSounds.PlayUnlock();
        }

        // ---------- Health, timer, game over ----------

        private void StartRun()
        {
            if (timerRunning || IsGameOver) return;
            health = maxHealth;
            timeLeft = timeLimitSeconds;
            timerRunning = true;
            hud.SetActive(true);
            SetObjective(StoryText.ObjSearch1F);
            RefreshHud();
        }

        public void TakeDamage(float amount)
        {
            if (IsGameOver) return;
            health = Mathf.Max(0f, health - amount);
            RefreshHud();
            StartCoroutine(DamageFlash());
            if (health <= 0f) StartCoroutine(FailAfter(1.0f, deathTitle, deathStory));
        }

        private IEnumerator DamageFlash()
        {
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                damageFlash.color = new Color(0.6f, 0f, 0f, 0.45f * (1f - t / 0.6f));
                yield return null;
            }
            damageFlash.color = Color.clear;
        }

        private void UpdateTimer()
        {
            if (!timerRunning || IsGameOver) return;
            timeLeft -= Time.deltaTime; // stops while a window is open (time scale 0)
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                RefreshHud();
                ShowFailScreen(timeUpTitle, timeUpStory);
                return;
            }
            RefreshHud();
        }

        private void RefreshHud()
        {
            if (hud == null) return;
            float k = maxHealth > 0f ? health / maxHealth : 0f;
            healthFill.anchorMax = new Vector2(k, 1f);
            healthFill.GetComponent<Image>().color = Color.Lerp(new Color(0.35f, 0.02f, 0.02f), new Color(0.75f, 0.08f, 0.06f), k);
            healthValue.text = Mathf.CeilToInt(health) + " / " + Mathf.CeilToInt(maxHealth);

            int secs = Mathf.CeilToInt(timeLeft);
            timerText.text = (secs / 60).ToString("00") + ":" + (secs % 60).ToString("00");
            bool urgent = timeLeft <= 60f;
            float pulse = urgent ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f;
            timerText.color = urgent ? new Color(0.9f, 0.15f, 0.1f, pulse) : PaleText;
        }

        private IEnumerator FailAfter(float seconds, string title, string story)
        {
            IsGameOver = true;
            yield return new WaitForSecondsRealtime(seconds);
            if (keypadPanel.activeSelf) keypadPanel.SetActive(false);
            ShowFailScreen(title, story);
        }

        private void ShowFailScreen(string title, string story)
        {
            IsGameOver = true;
            timerRunning = false;
            hud.SetActive(false);
            StopHints();
            if (centerPrompt != null) centerPrompt.SetActive(false);
            failTitleText.text = title;
            failStoryText.text = story;
            failPanel.SetActive(true);
            SetPlayerFrozen(true);
        }

        /// <summary>Subtitle after the Room 8 ghost; replaces whatever hint is showing.</summary>
        public void ShowStartledSubtitle(string text, float shakeSeconds)
        {
            StopHints();
            ShowHint(text);
        }

        /// <summary>Called by the front door. Ends the game only after the power is back.</summary>
        public void TryExit()
        {
            if (IsGameOver) return;
            if (!IsPowerRestored)
            {
                ShowHint(exitNotReadyHint);
                return;
            }
            StartCoroutine(EndingSequence());
        }

        // ---------- Screens ----------

        private void ShowStartScreen()
        {
            startPanel.SetActive(true);
            endPanel.SetActive(false);
            SetPlayerFrozen(true);
        }

        private void StartGame()
        {
            startPanel.SetActive(false);
            StartCoroutine(StartSequence());
        }

        // 開始遊戲: intro video, then the full-screen story text
        private IEnumerator StartSequence()
        {
            yield return PlayIntroVideo();
            yield return IntroRoutine();
        }

        // 繼續遊戲: skip the video and the story text
        private void ContinueGame()
        {
            startPanel.SetActive(false);
            SetPlayerFrozen(false);
            StartRun();
        }

        private IEnumerator PlayIntroVideo() { yield return PlayVideo("IntroVideo.mp4", true); }

        /// <summary>Plays a full-screen video from StreamingAssets (any key / click skips it).</summary>
        private IEnumerator PlayVideo(string fileName, bool resumeMusic)
        {
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, fileName);
            if (!System.IO.File.Exists(path)) yield break;

            var rt = new RenderTexture(1920, 1080, 0);
            videoImage.texture = rt;
            if (videoPlayer == null)
            {
                videoPlayer = gameObject.AddComponent<VideoPlayer>();
                var audioOut = gameObject.AddComponent<AudioSource>();
                audioOut.playOnAwake = false;
                audioOut.ignoreListenerPause = true;
                videoPlayer.playOnAwake = false;
                videoPlayer.source = VideoSource.Url;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                videoPlayer.isLooping = false;
                videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                videoPlayer.EnableAudioTrack(0, true);
                videoPlayer.SetTargetAudioSource(0, audioOut);
            }
            videoPlayer.url = path;
            videoPlayer.targetTexture = rt;
            videoPlayer.Prepare();

            float waited = 0f;
            while (!videoPlayer.isPrepared && waited < 6f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!videoPlayer.isPrepared)
            {
                rt.Release();
                yield break; // could not load: go straight to the story text
            }

            videoPanel.SetActive(true);
            if (bgmSource != null) bgmSource.Pause();
            bool finished = false;
            VideoPlayer.EventHandler onEnd = _ => finished = true;
            videoPlayer.loopPointReached += onEnd;
            videoPlayer.Play();

            float started = Time.unscaledTime;
            while (!finished)
            {
                bool skip = Time.unscaledTime - started > 0.6f &&
                            ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                             (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame));
                if (skip) break;
                yield return null;
            }

            videoPlayer.loopPointReached -= onEnd;
            videoPlayer.Stop();
            videoPanel.SetActive(false);
            rt.Release();
            if (bgmSource != null && resumeMusic) bgmSource.UnPause();
        }

        private IEnumerator IntroRoutine()
        {
            yield return PlayPages(new[]
            {
                new StoryPage(StoryText.CommissionLetter, "", true, 31),
                new StoryPage(StoryText.ArrivalText, "", false, 40),
                new StoryPage(introLine1, introLine2, false, 46),
            });
            introPanel.SetActive(false);
            SetPlayerFrozen(false);
            StartRun();
        }

        private IEnumerator EndingSequence()
        {
            IsGameOver = true;
            timerRunning = false;
            hud.SetActive(false);
            StopHints();
            StopGuidance();
            SetPlayerFrozen(true);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return PlayVideo("OutroVideo.mp4", false); // ending video, then the epilogue text
            if (bgmSource != null) bgmSource.Pause();          // quiet for the epilogue
            yield return PlayPages(new[]
            {
                new StoryPage(StoryText.EpilogueDoor, "", false, 42),
                new StoryPage(StoryText.EpilogueReport, "", false, 36),
                new StoryPage(StoryText.EpilogueDaughter, "", false, 38),
            });
            introPanel.SetActive(false);
            ShowEndScreen();
        }

        private struct StoryPage
        {
            public string body, accent;
            public bool left;
            public int size;
            public StoryPage(string b, string a, bool l, int s) { body = b; accent = a; left = l; size = s; }
        }

        /// <summary>Full-screen story pages. Click / any key: show the whole page, then go to the next one.</summary>
        private IEnumerator PlayPages(StoryPage[] pages)
        {
            introPanel.SetActive(true);
            RectTransform r1 = introText1.rectTransform, r2 = introText2.rectTransform;
            foreach (StoryPage page in pages)
            {
                introText1.fontSize = page.size;
                introText1.alignment = page.left ? TextAnchor.UpperLeft : TextAnchor.UpperCenter;
                introText1.lineSpacing = 1.15f;
                r1.anchorMin = r1.anchorMax = new Vector2(0.5f, 0.5f);
                r1.pivot = new Vector2(0.5f, 1f);
                r1.sizeDelta = new Vector2(page.left ? 1250 : 1500, 860);

                // Centre the whole block on the screen
                introText1.text = page.body;
                float h = introText1.preferredHeight;
                bool hasAccent = !string.IsNullOrEmpty(page.accent);
                float total = h + (hasAccent ? 120f : 0f);
                float top = total * 0.5f + 30f;
                r1.anchoredPosition = new Vector2(0, top);
                r2.anchorMin = r2.anchorMax = new Vector2(0.5f, 0.5f);
                r2.pivot = new Vector2(0.5f, 1f);
                r2.sizeDelta = new Vector2(1700, 110);
                r2.anchoredPosition = new Vector2(0, top - h - 50f);

                introText1.text = "";
                introText2.text = "";
                introContinueText.text = "";
                yield return null;

                yield return TypeSkippable(introText1, page.body, page.left ? 0.022f : 0.04f);
                if (hasAccent)
                {
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return TypeSkippable(introText2, page.accent, 0.04f);
                }

                introContinueText.text = "— 點擊任意處繼續 —";
                yield return null;
                while (!PageClicked()) yield return null;
                yield return null;
            }
        }

        private IEnumerator TypeSkippable(Text target, string message, float speed)
        {
            float t = 0f;
            int shown = 0;
            while (shown < message.Length)
            {
                if (PageClicked())
                {
                    target.text = message;
                    yield return null;
                    yield break;
                }
                t += Time.unscaledDeltaTime;
                int want = Mathf.Min(message.Length, Mathf.FloorToInt(t / speed));
                if (want != shown)
                {
                    shown = want;
                    target.text = message.Substring(0, shown);
                }
                yield return null;
            }
        }

        private static bool PageClicked()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        private IEnumerator TypeText(Text target, string message, float speed)
        {
            for (int i = 1; i <= message.Length; i++)
            {
                target.text = message.Substring(0, i);
                yield return new WaitForSecondsRealtime(speed);
            }
        }

        private void CloseIntro()
        {
            if (!introReady) return;
            introReady = false;
            introPanel.SetActive(false);
            SetPlayerFrozen(false);
            StartRun();
        }

        // ---------- Safe keypad ----------

        public void OpenKeypad(SafeBox safe)
        {
            if (IsMenuOpen) return;
            activeSafe = safe;
            keypadCode = "";
            RefreshKeypad(PaleText);
            keypadPanel.SetActive(true);
            SetPlayerFrozen(true);
        }

        private void CloseKeypad()
        {
            keypadPanel.SetActive(false);
            activeSafe = null;
            SetPlayerFrozen(false);
        }

        private void KeypadDigit(int digit)
        {
            if (keypadCode.Length >= 4) return;
            keypadCode += digit.ToString();
            RefreshKeypad(PaleText);
        }

        private void KeypadClear()
        {
            keypadCode = "";
            RefreshKeypad(PaleText);
        }

        private void KeypadConfirm()
        {
            if (activeSafe == null) return;
            if (activeSafe.CheckCode(keypadCode))
            {
                SafeBox safe = activeSafe;
                CloseKeypad();
                safe.Open();
            }
            else
            {
                if (keypadFlash != null) StopCoroutine(keypadFlash);
                keypadFlash = StartCoroutine(KeypadWrong());
                StartCoroutine(ElectricShock());
            }
        }

        private IEnumerator KeypadWrong()
        {
            keypadDisplay.text = "密碼錯誤";
            keypadDisplay.color = new Color(0.9f, 0.15f, 0.12f);
            yield return new WaitForSecondsRealtime(0.9f);
            keypadCode = "";
            RefreshKeypad(PaleText);
            keypadFlash = null;
        }

        private IEnumerator ElectricShock()
        {
            if (sfxSource != null && zapClip != null) sfxSource.PlayOneShot(zapClip, 0.9f);
            ShowHint(shockHint);
            TakeDamage(shockDamage);
            if (health <= 0f) yield break;

            Vector2 home = keypadFrame != null ? keypadFrame.anchoredPosition : Vector2.zero;
            float[] flashes = { 0.9f, 0.15f, 0.75f, 0.05f, 0.55f, 0.1f, 0.35f, 0f };
            foreach (float a in flashes)
            {
                shockFlash.color = new Color(0.75f, 0.9f, 1f, a);
                if (keypadFrame != null) keypadFrame.anchoredPosition = home + Random.insideUnitCircle * 22f;
                yield return new WaitForSecondsRealtime(0.05f);
            }
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                if (keypadFrame != null) keypadFrame.anchoredPosition = home + Random.insideUnitCircle * 8f * (1f - t / 0.4f);
                yield return null;
            }
            shockFlash.color = Color.clear;
            if (keypadFrame != null) keypadFrame.anchoredPosition = home;
        }

        // Electric buzz + crackle, made in code so no audio file is needed
        private static AudioClip MakeZapClip()
        {
            const int rate = 44100;
            const float length = 0.7f;
            int count = (int)(rate * length);
            float[] data = new float[count];
            var rng = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Exp(-t * 4f) * Mathf.Clamp01(t * 200f);
                float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 95f * t)) * 0.35f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.2f;
                float crackle = (float)(rng.NextDouble() * 2 - 1) * (rng.NextDouble() < 0.35 ? 0.8f : 0.15f);
                data[i] = Mathf.Clamp((buzz + crackle) * env, -1f, 1f) * 0.8f;
            }
            AudioClip clip = AudioClip.Create("Zap", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------- Blackout after the safe ----------

        /// <summary>Called the moment the key is taken out of the safe.</summary>
        public void TriggerSafeBlackout()
        {
            CutPower();
            StopHints(); // the blackout interrupts whatever was showing
            ShowHint(blackoutHint);
            StartCoroutine(AfterBlackoutHint());
            StoryContent.OnSafeBlackout();
        }

        private IEnumerator AfterBlackoutHint()
        {
            while (hintRoutine != null) yield return null; // wait for "跳電了？" to finish

            if (PlayerHasLantern())
            {
                ShowLightPrompt();
            }
            else
            {
                waitingForLantern = true;
                ShowHint(noLanternHint);
            }
        }

        /// <summary>Called by ITOLantern when the lantern is picked up.</summary>
        public void OnLanternPickedUp()
        {
            lanternPickedUp = true;
            StoryContent.OnLanternTaken();
            if (room5Hint == null || !room5Hint.Visited) StartGuidanceToStudy();
            if (waitingForLantern)
            {
                waitingForLantern = false;
                ShowLightPrompt();
            }
        }

        private bool PlayerHasLantern()
        {
            return lanternPickedUp || FindAnyObjectByType<ITOLantern>() == null;
        }

        private void ShowLightPrompt()
        {
            if (IsLanternLightOn())
            {
                ShowHint(afterLightHint);
                StoryContent.OnLanternLitAfterBlackout();
                return;
            }
            centerPrompt.SetActive(true);
            waitingForLanternLight = true;
        }

        private bool IsLanternLightOn()
        {
            ItemUsageSystem usage = ItemUsageSystem.Instance;
            return usage != null && usage._light != null && usage._light.activeInHierarchy;
        }

        private void CheckLanternLight()
        {
            if (centerPrompt != null && centerPrompt.activeSelf)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 3f);
                centerPromptText.color = new Color(PaleText.r, PaleText.g, PaleText.b, pulse);
            }

            if (!waitingForLanternLight || !IsLanternLightOn()) return;
            waitingForLanternLight = false;
            centerPrompt.SetActive(false);
            ShowHint(afterLightHint);
            StoryContent.OnLanternLitAfterBlackout();
        }

        // ---------- Document reader (diary) ----------

        public void OpenDocument(string title, string body)
        {
            documentTitle.text = title;
            documentBody.text = body;
            documentPanel.SetActive(true);
            documentOpenedFrame = Time.frameCount;
            SetPlayerFrozen(true);
        }

        // ---------- Proximity prompt (used by the diary) ----------

        private Text proximityText;
        private int proximityFrame = -1;

        /// <summary>Shows a small prompt under the crosshair for this frame.</summary>
        public void ShowProximityPrompt(string text)
        {
            if (proximityText == null || IsMenuOpen) return;
            proximityText.text = text;
            proximityText.enabled = true;
            proximityFrame = Time.frameCount;
        }

        private void LateUpdate()
        {
            if (IsMenuOpen) lastMenuOpenFrame = Time.frameCount;
            if (proximityText != null && proximityText.enabled && Time.frameCount > proximityFrame)
                proximityText.enabled = false;
        }

        // ---------- Inventory (I key) ----------

        private void HandleInventoryKey()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            bool toggle = kb.iKey.wasPressedThisFrame || (inventoryOpen && kb.escapeKey.wasPressedThisFrame);
            if (!toggle) return;
            if (!inventoryOpen && (IsMenuOpen || !timerRunning)) return; // only during play

            Inventory inv = Inventory.Instance;
            if (inv == null || inv.Panel == null) return;

            inventoryOpen = !inventoryOpen;
            inv.Panel.SetActive(inventoryOpen);
            if (inventoryOpen && UIInventory.Instance != null) UIInventory.Instance.UpdateUI();

            // Free the mouse to click items, and stop the view from turning; the game keeps running
            if (player != null) player.isInteracting = inventoryOpen;
            if (PlayerInteract.Instance != null) PlayerInteract.Instance.enabled = !inventoryOpen;
            if (playerInput != null)
            {
                playerInput.cursorLocked = !inventoryOpen;
                playerInput.cursorInputForLook = !inventoryOpen;
                playerInput.look = Vector2.zero;
            }
            Cursor.lockState = inventoryOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = inventoryOpen;
        }

        private void CloseInventoryIfOpen()
        {
            if (!inventoryOpen) return;
            inventoryOpen = false;
            if (Inventory.Instance != null && Inventory.Instance.Panel != null) Inventory.Instance.Panel.SetActive(false);
        }

        // ---------- Turn-by-turn guidance ----------

        private static readonly Vector3 StudyDoorFront = new Vector3(-4.0f, 3.0f, -26.1f);  // corridor side of Glass_Door_6
        private static readonly Vector3 FrontDoorInside = new Vector3(-6.94f, 0f, -1.4f);  // in front of OutDoor_2
        private const string StairsPath = "Environment/Stairs/Stairs";
        private const string BasementStairsPath = "Environment/Cellar/Stairs/Bodrum_Stairs";

        private bool stairsReady;
        private Vector3 stairsBottom, stairsTop, basementBottom, basementTop;
        private Bounds stairsBounds, basementStairsBounds;

        /// <summary>Starts on-screen directions (左轉 / 右轉 / 往前走) to a place on a given floor (0 = basement, 1 = 1F, 2 = 2F).</summary>
        public void StartGuidance(string title, Vector3 target, int floor, System.Func<bool> isDone)
        {
            navTitle = title;
            navTarget = target;
            navTargetFloor = floor;
            navDone = isDone;
            if (!stairsReady) PrepareStairs();
        }

        public void StartGuidanceToStudy()
        {
            StartGuidance("前往二樓書房", StudyDoorFront, 2, () =>
                Vector3.Distance(PlayerFeet(), StudyDoorFront) < 2.0f || (room5Hint != null && room5Hint.Visited));
        }

        private AreaHint room5Hint;
        public void RegisterRoom5Hint(AreaHint hint) { room5Hint = hint; }

        private void StopGuidance()
        {
            navTargetFloor = -1;
            if (navText != null) navText.enabled = false;
        }

        private Vector3 PlayerFeet()
        {
            if (playerTransform == null && player != null) playerTransform = player.transform;
            return playerTransform != null ? playerTransform.position + Vector3.down * 0.9f : Vector3.zero;
        }

        private static int FloorOf(float y)
        {
            if (y < -1.5f) return 0;
            if (y > 1.8f) return 2;
            return 1;
        }

        private void PrepareStairs()
        {
            stairsReady = true;
            Transform s1 = ManorSetup.FindByPath(StairsPath);
            Transform s0 = ManorSetup.FindByPath(BasementStairsPath);
            if (s1 != null) MeasureStairs(s1, out stairsBottom, out stairsTop, out stairsBounds);
            if (s0 != null) MeasureStairs(s0, out basementBottom, out basementTop, out basementStairsBounds);
        }

        // Finds which end of a staircase is low and which is high by casting rays down at both ends.
        private static void MeasureStairs(Transform stairs, out Vector3 bottom, out Vector3 top, out Bounds bounds)
        {
            bounds = ManorSetup.GetBounds(stairs);
            Vector3 axis = bounds.size.x > bounds.size.z ? Vector3.right : Vector3.forward;
            float half = (bounds.size.x > bounds.size.z ? bounds.extents.x : bounds.extents.z) - 0.25f;
            Vector3 a = bounds.center + axis * half, b = bounds.center - axis * half;
            float ha = GroundHeight(a, bounds), hb = GroundHeight(b, bounds);
            bool aIsLow = ha < hb;
            Vector3 lowEnd = aIsLow ? a : b, highEnd = aIsLow ? b : a;
            Vector3 outward = (lowEnd - highEnd).normalized;
            bottom = lowEnd + outward * 1.0f;
            bottom.y = Mathf.Min(ha, hb);
            top = highEnd - outward * 1.0f;
            top.y = Mathf.Max(ha, hb);
        }

        private static float GroundHeight(Vector3 p, Bounds b)
        {
            var origin = new Vector3(p.x, b.max.y + 0.5f, p.z);
            foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, b.size.y + 2f))
                if (!hit.collider.isTrigger) return hit.point.y;
            return b.center.y;
        }

        private void UpdateNavigation()
        {
            if (navText == null) return;
            if (navTargetFloor < 0 || IsGameOver || IsMenuOpen || inventoryOpen)
            {
                navText.enabled = false;
                return;
            }
            if (navDone != null && navDone())
            {
                StopGuidance();
                return;
            }

            Vector3 feet = PlayerFeet();
            int floor = FloorOf(feet.y);
            Vector3 waypoint = navTarget;
            string action = null;

            if (floor != navTargetFloor)
            {
                bool goingUp = navTargetFloor > floor;
                bool basementLeg = floor == 0 || (floor == 1 && navTargetFloor == 0);
                Vector3 low = basementLeg ? basementBottom : stairsBottom;
                Vector3 high = basementLeg ? basementTop : stairsTop;
                Bounds sb = basementLeg ? basementStairsBounds : stairsBounds;
                Vector3 start = goingUp ? low : high, end = goingUp ? high : low;

                bool onStairs = sb.size != Vector3.zero && sb.Contains(new Vector3(feet.x, Mathf.Clamp(feet.y, sb.min.y, sb.max.y), feet.z));
                if (onStairs || Flat(feet - start).magnitude < 1.3f)
                {
                    waypoint = end;
                    action = goingUp ? "↑ 上樓梯" : "↓ 下樓梯";
                }
                else waypoint = start;
            }

            Vector3 to = Flat(waypoint - feet);
            float dist = to.magnitude;
            if (action == null)
            {
                Camera cam = Camera.main;
                Vector3 fwd = cam != null ? Flat(cam.transform.forward) : Vector3.forward;
                float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
                if (Mathf.Abs(angle) < 30f) action = "↑ 往前走";
                else if (Mathf.Abs(angle) > 140f) action = "↓ 向後轉";
                else if (angle < 0f) action = "← 向左轉";
                else action = "→ 向右轉";
                if (floor != navTargetFloor) action += "（往樓梯）";
            }

            navText.enabled = true;
            navText.text = navTitle + "　　" + action + "　　約 " + Mathf.CeilToInt(dist) + " 公尺";
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------- Book pages ----------

        private void SetGuidePage(int page)
        {
            guidePage = Mathf.Clamp(page, 0, 1);
            guidePage1.SetActive(guidePage == 0);
            guidePage2.SetActive(guidePage == 1);
            guidePageLabel.text = (guidePage + 1) + " / 2　　" + (guidePage == 0 ? "按 D 或 → 下一頁" : "按 A 或 ← 上一頁");
            if (guidePage == 1) UpdatePlayerDot();
        }

        // Map: world X → map X, world -Z → map Y (the front door is at the bottom).
        private const float MapScale = 15f;               // pixels per metre
        private static readonly Vector2 MapOrigin = new Vector2(-21f, 1f); // world (x, z) at the map's bottom-left

        private static Vector2 MapPoint(float x, float z)
        {
            return new Vector2((x - MapOrigin.x) * MapScale, (MapOrigin.y - z) * MapScale);
        }

        private void UpdatePlayerDot()
        {
            if (playerDot == null) return;
            Vector3 feet = PlayerFeet();
            int floor = FloorOf(feet.y); // 0 basement, 1 1F, 2 2F
            int panel = floor == 1 ? 0 : floor == 2 ? 1 : 2;
            playerDot.SetParent(mapPanels[panel], false);
            playerDot.anchoredPosition = MapPoint(feet.x, feet.z);
        }

        // ---------- Controls guide ----------

        public void OpenControlsGuide()
        {
            if (guidePanel.activeSelf || Time.frameCount - guideClosedFrame < 10) return;
            guidePanel.SetActive(true);
            SetGuidePage(0);
            guideOpenedFrame = Time.frameCount;
            SetPlayerFrozen(true);
        }

        private void CloseControlsGuide()
        {
            if (Time.frameCount - guideOpenedFrame < 2) return;
            guidePanel.SetActive(false);
            guideClosedFrame = Time.frameCount;
            SetPlayerFrozen(false);
        }

        private void CloseDocument()
        {
            if (Time.frameCount - documentOpenedFrame < 2) return;
            documentPanel.SetActive(false);
            SetPlayerFrozen(false);
        }

        private void RefreshKeypad(Color color)
        {
            string shown = "";
            for (int i = 0; i < 4; i++) shown += (i < keypadCode.Length ? keypadCode[i].ToString() : "_") + (i < 3 ? "  " : "");
            keypadDisplay.text = shown;
            keypadDisplay.color = color;
        }

        private void HandleMenuKeyboard()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (introPanel.activeSelf) return; // story pages read the keys themselves

            if (guidePanel.activeSelf)
            {
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame))
                    CloseControlsGuide();
                else if (kb != null && (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)) SetGuidePage(1);
                else if (kb != null && (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)) SetGuidePage(0);
                return;
            }

            if (documentPanel.activeSelf)
            {
                bool justOpened = Time.frameCount - documentOpenedFrame < 2; // ignore the E press that opened it
                if (!justOpened && kb != null && (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame)) CloseDocument();
                return;
            }

            if (!keypadPanel.activeSelf || kb == null) return;

            Key[] digitKeys = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            Key[] numpadKeys = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };
            for (int d = 0; d <= 9; d++)
            {
                if (kb[digitKeys[d]].wasPressedThisFrame || kb[numpadKeys[d]].wasPressedThisFrame)
                    KeypadDigit(d);
            }
            if (kb.backspaceKey.wasPressedThisFrame) KeypadClear();
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) KeypadConfirm();
            if (kb.escapeKey.wasPressedThisFrame) CloseKeypad();
        }

        private void ShowEndScreen()
        {
            IsGameOver = true;
            timerRunning = false;
            hud.SetActive(false);
            StopHints();
            endPanel.SetActive(true);
            SetPlayerFrozen(true);
        }

        private void RestartGame()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }
#if UNITY_EDITOR
            // The scene is not in Build Settings: reload it by path (Editor only).
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError("Add this scene to Build Profiles to allow restarting.");
#endif
        }

        // ---------- Pause menu (Esc) ----------

        private GameObject pausePanel;

        private void HandlePauseKey()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (pausePanel != null && pausePanel.activeSelf)
            {
                ResumeGame();
                return;
            }
            // Only during normal play (Esc still closes the inventory, documents, keypad and letters first)
            if (pausePanel == null || IsMenuOpen || inventoryOpen || IsPlayerBusy || !timerRunning || IsGameOver || RecentlyClosedMenu) return;
            pausePanel.SetActive(true);
            SetPlayerFrozen(true);
            AudioListener.pause = true;
        }

        private void ResumeGame()
        {
            if (pausePanel == null || !pausePanel.activeSelf) return;
            pausePanel.SetActive(false);
            AudioListener.pause = false;
            SetPlayerFrozen(false);
        }

        private void BuildPausePanel(Transform canvas)
        {
            Image bg = CreateImage(canvas, "PausePanel", new Color(0.01f, 0.012f, 0.018f, 0.78f));
            Stretch(bg.rectTransform, 0);
            pausePanel = bg.gameObject;

            Text title = CreateText(pausePanel.transform, "PauseTitle", "暫　停", 96, PaleText, titleFont);
            SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(900, 140));
            AddShadow(title.gameObject, Color.black, new Vector2(3, -3));

            Text tip = CreateText(pausePanel.transform, "PauseTip", "按 Esc 繼續遊戲", 30, MistGrey, bodyFont);
            SetRect(tip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 55), new Vector2(900, 50));

            CreateButton(pausePanel.transform, "繼續遊戲", new Vector2(0, -90), ResumeGame);
            CreateButton(pausePanel.transform, "離開遊戲", new Vector2(0, -190), QuitGame);
            pausePanel.SetActive(false);
        }

        private void QuitGame()
        {
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetPlayerFrozen(bool frozen)
        {
            if (frozen) CloseInventoryIfOpen();
            Time.timeScale = frozen ? 0f : 1f;

            if (player != null) player.isInteracting = frozen;
            if (PlayerInteract.Instance != null) PlayerInteract.Instance.enabled = !frozen;

            if (playerInput != null)
            {
                playerInput.cursorLocked = !frozen;
                playerInput.cursorInputForLook = !frozen;
                playerInput.look = Vector2.zero;
                playerInput.move = Vector2.zero;
                playerInput.interact = false;      // the key that closed a window must not
                playerInput.useFlashlight = false; // also trigger something in the world
            }

            Cursor.lockState = frozen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = frozen;
        }

        private bool IsPlayerLight(Light light)
        {
            if (player != null && light.transform.IsChildOf(player.transform)) return true;
            Camera cam = Camera.main;
            if (cam != null && light.transform.IsChildOf(cam.transform)) return true;
            return false;
        }

        // ---------- Interact texts ----------

        // Makes the item usage texts bigger and lets them show Chinese characters.
        private void SetUpInteractTexts()
        {
            TMP_FontAsset cjkFont = FindChineseFont();
            if (cjkFont != null && TMP_Settings.instance != null)
            {
                if (TMP_Settings.fallbackFontAssets == null)
                    TMP_Settings.fallbackFontAssets = new List<TMP_FontAsset>();
                if (!TMP_Settings.fallbackFontAssets.Contains(cjkFont))
                    TMP_Settings.fallbackFontAssets.Add(cjkFont);
            }

            var texts = new List<TMP_Text>();
            if (PlayerInteract.Instance != null && PlayerInteract.Instance.interactTextUI != null)
                texts.Add(PlayerInteract.Instance.interactTextUI);
            if (InteractMessageScript.Instance != null)
                texts.AddRange(InteractMessageScript.Instance.GetComponentsInChildren<TMP_Text>(true));

            foreach (TMP_Text text in texts)
            {
                text.fontSize *= interactTextScale;
                text.fontSizeMax *= interactTextScale;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private static TMP_FontAsset FindChineseFont()
        {
            foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && font.name.Contains("CJK")) return font;
            }
            try
            {
                return TMP_FontAsset.CreateFontAsset("Microsoft JhengHei", "Regular");
            }
            catch
            {
                return null;
            }
        }

        // ---------- Hints ----------

        private void StopHints()
        {
            hintQueue.Clear();
            if (hintRoutine != null) StopCoroutine(hintRoutine);
            hintRoutine = null;
            hintGroup.alpha = 0f;
        }

        // Longer hints stay a little longer so they can be read
        private float ReadTime(string message)
        {
            return hintDuration + Mathf.Min(1.4f, message.Length * 0.035f);
        }

        private IEnumerator HintQueueRoutine()
        {
            const float fade = HintFade;

            while (hintQueue.Count > 0)
            {
                string message = hintQueue.Dequeue();
                hintText.text = "";

                for (float t = 0; t < fade; t += Time.unscaledDeltaTime)
                {
                    hintGroup.alpha = t / fade;
                    yield return null;
                }
                hintGroup.alpha = 1f;

                // Typewriter effect
                for (int i = 1; i <= message.Length; i++)
                {
                    hintText.text = message.Substring(0, i);
                    yield return new WaitForSecondsRealtime(typeSpeed);
                }

                yield return new WaitForSecondsRealtime(ReadTime(message));

                for (float t = 0; t < fade; t += Time.unscaledDeltaTime)
                {
                    hintGroup.alpha = 1f - t / fade;
                    yield return null;
                }
                hintGroup.alpha = 0f;
                yield return new WaitForSecondsRealtime(0.08f);
            }
            hintRoutine = null;
        }

        // ---------- Menu animation ----------

        private void AnimateMenu()
        {
            float time = Time.unscaledTime;

            // Flickering title, like a failing light bulb
            float flicker = Mathf.PerlinNoise(time * 6f, 0.3f) > 0.18f ? 1f : 0.25f;
            float pulse = 0.8f + 0.2f * Mathf.Sin(time * 1.6f);
            Color c = BloodRed * (pulse * flicker);
            c.a = 1f;
            if (startTitleText != null) startTitleText.color = c;
            if (endTitleText != null) endTitleText.color = c;
            if (failTitleText != null) failTitleText.color = c;

            // Drifting fog
            if (fogLayers == null) return;
            for (int i = 0; i < fogLayers.Length; i++)
            {
                float speed = 18f + i * 11f;
                float x = Mathf.Repeat(time * speed + i * 600f, 2400f) - 1200f;
                fogLayers[i].anchoredPosition = new Vector2(x, fogLayers[i].anchoredPosition.y);
            }
        }

        // ---------- UI building ----------

        private void BuildUI()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform);
            }

            var canvasGO = new GameObject("PuzzleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            Texture2D fogTex = MakeFogTexture();
            Texture2D vignetteTex = MakeVignetteTexture();

            // Hint (lower middle, soft dark band)
            var hintBox = CreateImage(canvasGO.transform, "HintBox", new Color(0f, 0f, 0f, 0.55f));
            hintBox.sprite = MakeSprite(MakeBandTexture());
            SetRect(hintBox.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1500, 120));
            hintGroup = hintBox.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintGroup.blocksRaycasts = false;
            hintText = CreateText(hintBox.transform, "HintText", "", 40, PaleText, bodyFont);
            Stretch(hintText.rectTransform, 40);
            AddShadow(hintText.gameObject, new Color(0, 0, 0, 0.9f));

            // Start screen: the illustrated title image if it exists, otherwise the drawn version
            startPanel = BuildImageStartPanel(canvasGO.transform);
            if (startPanel == null)
            {
                startPanel = CreateMenuPanel(canvasGO.transform, "StartPanel", fogTex, vignetteTex);
                startTitleText = CreateTitleBlock(startPanel.transform, gameTitle, gameTitleEnglish, startStory);
                CreateButton(startPanel.transform, "開始遊戲", new Vector2(0, -170), StartGame);
                CreateButton(startPanel.transform, "繼續遊戲", new Vector2(0, -270), ContinueGame);
            }

            // End screen
            endPanel = CreateMenuPanel(canvasGO.transform, "EndPanel", fogTex, vignetteTex);
            endTitleText = CreateTitleBlock(endPanel.transform, endTitle, StoryText.EndSubtitle, endStory);
            CreateButton(endPanel.transform, "再次挑戰", new Vector2(0, -170), RestartGame);
            CreateButton(endPanel.transform, "離開", new Vector2(0, -270), QuitGame);
            endPanel.SetActive(false);

            failPanel = CreateMenuPanel(canvasGO.transform, "FailPanel", fogTex, vignetteTex);
            failTitleText = CreateTitleBlock(failPanel.transform, deathTitle, "GAME OVER", deathStory);
            failStoryText = failPanel.transform.Find("Story").GetComponent<Text>();
            CreateButton(failPanel.transform, "再次挑戰", new Vector2(0, -170), RestartGame);
            CreateButton(failPanel.transform, "離開", new Vector2(0, -270), QuitGame);
            failPanel.SetActive(false);

            BuildPausePanel(canvasGO.transform);

            BuildHud(canvasGO.transform);

            // Directions banner (top centre)
            navText = CreateText(canvasGO.transform, "Navigation", "", 32, new Color(0.95f, 0.85f, 0.6f), bodyFont);
            SetRect(navText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1100, 50));
            AddShadow(navText.gameObject, Color.black, new Vector2(2, -2));
            navText.enabled = false;

            BuildVideoPanel(canvasGO.transform);

            BuildIntroPanel(canvasGO.transform, vignetteTex);
            BuildKeypadPanel(canvasGO.transform);
            BuildCenterPrompt(canvasGO.transform);
            BuildDocumentPanel(canvasGO.transform, vignetteTex);
            BuildGuidePanel(canvasGO.transform, vignetteTex);

            proximityText = CreateText(canvasGO.transform, "ProximityPrompt", "", 34, PaleText, bodyFont);
            SetRect(proximityText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(900, 60));
            AddShadow(proximityText.gameObject, Color.black, new Vector2(2, -2));
            proximityText.enabled = false;

            // Full-screen flash for the electric shock (on top of everything)
            shockFlash = CreateImage(canvasGO.transform, "ShockFlash", Color.clear);
            Stretch(shockFlash.rectTransform, 0);
            shockFlash.raycastTarget = false;

            // Hints stay readable above the keypad / diary; the shock flash covers everything
            hintGroup.transform.SetAsLastSibling();
            damageFlash.transform.SetAsLastSibling();
            shockFlash.transform.SetAsLastSibling();

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.ignoreListenerPause = true;
            zapClip = MakeZapClip();

            CollectFogLayers();
        }

        private void BuildIntroPanel(Transform parent, Texture2D vignetteTex)
        {
            var bg = CreateImage(parent, "IntroPanel", new Color(0f, 0f, 0f, 0.97f));
            Stretch(bg.rectTransform, 0);

            var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            vignette.transform.SetParent(bg.transform, false);
            var vRaw = vignette.GetComponent<RawImage>();
            vRaw.texture = vignetteTex;
            vRaw.color = new Color(0.25f, 0f, 0f, 1f);
            vRaw.raycastTarget = false;
            Stretch(vRaw.rectTransform, 0);

            introText1 = CreateText(bg.transform, "Line1", "", 46, PaleText, bodyFont);
            SetRect(introText1.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1700, 120));
            AddShadow(introText1.gameObject, new Color(0, 0, 0, 1f));

            introText2 = CreateText(bg.transform, "Line2", "", 50, new Color(0.85f, 0.3f, 0.25f), bodyFont);
            SetRect(introText2.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1700, 120));
            AddShadow(introText2.gameObject, new Color(0, 0, 0, 1f));

            introContinueText = CreateText(bg.transform, "Continue", "", 28, MistGrey, bodyFont);
            SetRect(introContinueText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 120), new Vector2(1000, 60));

            introPanel = bg.gameObject;
            introPanel.SetActive(false);
        }

        private void BuildCenterPrompt(Transform parent)
        {
            var band = CreateImage(parent, "CenterPrompt", new Color(0f, 0f, 0f, 0.55f));
            band.sprite = MakeSprite(MakeBandTexture());
            SetRect(band.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1100, 200));
            band.raycastTarget = false;

            centerPromptText = CreateText(band.transform, "Prompt", lightOnPrompt, 72, PaleText, bodyFont);
            SetRect(centerPromptText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(1100, 100));
            AddShadow(centerPromptText.gameObject, new Color(0, 0, 0, 1f), new Vector2(3, -3));

            var sub = CreateText(band.transform, "Sub", lightOnSubPrompt, 30, MistGrey, bodyFont);
            SetRect(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -55), new Vector2(1100, 50));

            centerPrompt = band.gameObject;
            centerPrompt.SetActive(false);
        }

        private void BuildDocumentPanel(Transform parent, Texture2D vignetteTex)
        {
            var dim = CreateImage(parent, "DocumentPanel", new Color(0f, 0f, 0f, 0.85f));
            Stretch(dim.rectTransform, 0);

            // Aged paper
            var paper = CreateImage(dim.transform, "Paper", new Color(0.80f, 0.74f, 0.62f, 1f));
            SetRect(paper.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1150, 980));
            paper.rectTransform.localRotation = Quaternion.Euler(0, 0, -0.8f);

            var stain = new GameObject("Stain", typeof(RectTransform), typeof(RawImage));
            stain.transform.SetParent(paper.transform, false);
            var stainRaw = stain.GetComponent<RawImage>();
            stainRaw.texture = vignetteTex;
            stainRaw.color = new Color(0.35f, 0.22f, 0.1f, 0.55f);
            stainRaw.raycastTarget = false;
            Stretch(stainRaw.rectTransform, 0);

            documentTitle = CreateText(paper.transform, "Title", "", 40, new Color(0.18f, 0.08f, 0.05f), titleFont);
            documentTitle.alignment = TextAnchor.UpperLeft;
            SetRect(documentTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(1000, 60));

            documentBody = CreateText(paper.transform, "Body", "", 29, new Color(0.15f, 0.1f, 0.08f), titleFont);
            documentBody.alignment = TextAnchor.UpperLeft;
            documentBody.lineSpacing = 1.15f;
            SetRect(documentBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -510), new Vector2(1000, 820));

            var tip = CreateText(dim.transform, "Tip", "按 Q、E 或 Esc 關閉", 24, MistGrey, bodyFont);
            SetRect(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(1200, 40));

            var closeButton = dim.gameObject.AddComponent<Button>();
            closeButton.transition = Selectable.Transition.None;
            closeButton.onClick.AddListener(CloseDocument);

            documentPanel = dim.gameObject;
            documentPanel.SetActive(false);
        }

        private void BuildGuidePanel(Transform parent, Texture2D vignetteTex)
        {
            var bg = CreateImage(parent, "GuidePanel", new Color(0.02f, 0.02f, 0.03f, 0.96f));
            Stretch(bg.rectTransform, 0);

            var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            vignette.transform.SetParent(bg.transform, false);
            var vRaw = vignette.GetComponent<RawImage>();
            vRaw.texture = vignetteTex;
            vRaw.color = new Color(0.2f, 0f, 0f, 1f);
            vRaw.raycastTarget = false;
            Stretch(vRaw.rectTransform, 0);

            var title = CreateText(bg.transform, "Title", "莊園手記", 80, BloodRed, titleFont);
            SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(1200, 120));
            AddShadow(title.gameObject, Color.black, new Vector2(3, -3));

            var line = CreateImage(bg.transform, "Line", new Color(0.45f, 0.06f, 0.06f, 0.8f));
            SetRect(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -180), new Vector2(700, 2));

            string text = "";
            foreach (string l in ControlLines) text += "・ " + l + "\n";
            var page1 = new GameObject("Page1", typeof(RectTransform));
            page1.transform.SetParent(bg.transform, false);
            Stretch((RectTransform)page1.transform, 0);
            guidePage1 = page1;
            var list = CreateText(page1.transform, "List", text.TrimEnd('\n'), 36, PaleText, bodyFont);
            list.alignment = TextAnchor.UpperLeft;
            list.lineSpacing = 1.25f;
            SetRect(list.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(60, -560), new Vector2(1250, 740));
            AddShadow(list.gameObject, new Color(0, 0, 0, 0.9f));

            guidePage2 = BuildMapPage(bg.transform);

            guidePageLabel = CreateText(bg.transform, "Page", "", 26, MistGrey, bodyFont);
            SetRect(guidePageLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 95), new Vector2(1000, 40));
            CreateSmallButton(bg.transform, "◀ 上一頁", new Vector2(-620, 95), () => SetGuidePage(0));
            CreateSmallButton(bg.transform, "下一頁 ▶", new Vector2(620, 95), () => SetGuidePage(1));

            var tip = CreateText(bg.transform, "Tip", "按 Q、E、F 或 Esc 闔上書", 26, MistGrey, bodyFont);
            SetRect(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 45), new Vector2(1000, 40));

            guidePanel = bg.gameObject;
            guidePanel.SetActive(false);
        }

        private void CreateSmallButton(Transform parent, string label, Vector2 position, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreateImage(parent, label, Color.white);
            SetRect(img.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), position, new Vector2(220, 56));
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.08f, 0.06f, 0.06f, 0.9f);
            colors.highlightedColor = new Color(0.35f, 0.06f, 0.06f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.pressedColor = new Color(0.2f, 0.03f, 0.03f, 1f);
            button.colors = colors;
            button.onClick.AddListener(onClick);
            var text = CreateText(img.transform, "Label", label, 26, PaleText, bodyFont);
            Stretch(text.rectTransform, 0);
        }

        // ----- Page 2: floor plans of the manor -----

        private struct MapRoom
        {
            public string name;
            public float x0, x1, z0, z1;
            public Color color;
            public MapRoom(string n, float a, float b, float c, float d, Color col) { name = n; x0 = a; x1 = b; z0 = c; z1 = d; color = col; }
        }

        private static readonly Color RoomColor = new Color(0.32f, 0.27f, 0.22f, 0.9f);
        private static readonly Color HallColor = new Color(0.2f, 0.18f, 0.16f, 0.9f);
        private static readonly Color KeyRoomColor = new Color(0.45f, 0.12f, 0.1f, 0.9f);

        private static readonly MapRoom[] Floor1 =
        {
            new MapRoom("走廊", -8.8f, -5.5f, -27.9f, 0f, HallColor),
            new MapRoom("廚房", -18.8f, -8.8f, -7.3f, 0f, RoomColor),
            new MapRoom("Room 4\n工作室", -18.6f, -8.8f, -17.4f, -7.3f, RoomColor),
            new MapRoom("Room 2\n餐廳", -18.5f, -8.8f, -27.9f, -17.4f, RoomColor),
            new MapRoom("廁所", -4.6f, 1.4f, -2.9f, 0f, RoomColor),
            new MapRoom("Room 3\n臥室", -4.6f, 5.6f, -16f, -2.9f, RoomColor),
            new MapRoom("上鎖的\n房間", -5.5f, -1.5f, -16f, -10f, KeyRoomColor),
            new MapRoom("樓梯", -5.5f, -3.4f, -23f, -17.5f, HallColor),
            new MapRoom("Room 1\n起居室", -3.4f, 7.6f, -28f, -16f, RoomColor),
        };

        private static readonly MapRoom[] Floor2 =
        {
            new MapRoom("走廊", -8.8f, -2.8f, -27.9f, -3.1f, HallColor),
            new MapRoom("Room 5\n書房", -2.8f, 6.4f, -27.9f, -17.9f, KeyRoomColor),
            new MapRoom("Room 7\n臥室", -2.8f, 6.4f, -14f, -4f, RoomColor),
            new MapRoom("Room 6\n會客室", -18.8f, -8.8f, -27f, -16f, RoomColor),
            new MapRoom("Room 8", -18.8f, -8.8f, -12.5f, -4f, RoomColor),
            new MapRoom("樓梯", -5.5f, -3.4f, -23f, -17.5f, HallColor),
        };

        private static readonly MapRoom[] Basement =
        {
            new MapRoom("地下室", -14.9f, 2.8f, -25.7f, -4.9f, HallColor),
            new MapRoom("儲藏室", -14.9f, -11.9f, -14f, -4.9f, RoomColor),
            new MapRoom("樓梯", -5.5f, -3.4f, -22.5f, -18f, RoomColor),
            new MapRoom("配電箱", -10f, -8f, -16.6f, -15.1f, KeyRoomColor),
        };

        private GameObject BuildMapPage(Transform parent)
        {
            var page = new GameObject("Page2", typeof(RectTransform));
            page.transform.SetParent(parent, false);
            Stretch((RectTransform)page.transform, 0);

            string[] titles = { "一樓", "二樓", "地下室" };
            MapRoom[][] floors = { Floor1, Floor2, Basement };
            Vector2 size = new Vector2(31f * MapScale, 30f * MapScale);
            for (int i = 0; i < 3; i++)
            {
                var frame = CreateImage(page.transform, "Map_" + titles[i], new Color(0.05f, 0.04f, 0.04f, 0.9f));
                SetRect(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 600f, -40f), size);
                var t = CreateText(frame.transform, "Title", titles[i], 34, BloodRed, titleFont);
                SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, 28), new Vector2(300, 50));

                var area = new GameObject("Area", typeof(RectTransform));
                area.transform.SetParent(frame.transform, false);
                var art = (RectTransform)area.transform;
                art.anchorMin = art.anchorMax = Vector2.zero;
                art.pivot = Vector2.zero;
                art.anchoredPosition = Vector2.zero;
                art.sizeDelta = size;
                mapPanels[i] = art;

                foreach (MapRoom r in floors[i])
                {
                    Vector2 a = MapPoint(r.x0, r.z1), b = MapPoint(r.x1, r.z0); // z1 is the larger z (closer to the door)
                    var room = CreateImage(area.transform, r.name, r.color);
                    room.rectTransform.anchorMin = room.rectTransform.anchorMax = Vector2.zero;
                    room.rectTransform.pivot = Vector2.zero;
                    room.rectTransform.anchoredPosition = new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y));
                    room.rectTransform.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) - new Vector2(3, 3);
                    room.raycastTarget = false;
                    var label = CreateText(room.transform, "Label", r.name, 18, PaleText, bodyFont);
                    Stretch(label.rectTransform, 0);
                }
            }

            // Markers
            AddMapMarker(mapPanels[0], "大門 ▼", -6.94f, 0.4f, new Color(0.9f, 0.75f, 0.3f));
            AddMapMarker(mapPanels[2], "配電箱 ●", -8.97f, -15.64f, new Color(0.95f, 0.35f, 0.2f));

            // "You are here"
            var dot = CreateImage(mapPanels[0], "PlayerDot", new Color(0.95f, 0.15f, 0.1f, 1f));
            playerDot = dot.rectTransform;
            playerDot.anchorMin = playerDot.anchorMax = Vector2.zero;
            playerDot.sizeDelta = new Vector2(16, 16);
            playerDotLabel = CreateText(dot.transform, "You", "你", 22, new Color(1f, 0.5f, 0.45f), bodyFont);
            SetRect(playerDotLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(60, 30));

            var legend = CreateText(page.transform, "Legend", "紅點＝你現在的位置　　紅色房間＝重要地點", 24, MistGrey, bodyFont);
            SetRect(legend.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(1200, 36));

            page.SetActive(false);
            return page;
        }

        private void AddMapMarker(RectTransform panel, string label, float x, float z, Color color)
        {
            var t = CreateText(panel, "Marker_" + label, label, 20, color, bodyFont);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero;
            t.rectTransform.sizeDelta = new Vector2(160, 30);
            t.rectTransform.anchoredPosition = MapPoint(x, z);
            AddShadow(t.gameObject, Color.black);
        }

        private void BuildKeypadPanel(Transform parent)
        {
            var dim = CreateImage(parent, "KeypadPanel", new Color(0f, 0f, 0f, 0.7f));
            Stretch(dim.rectTransform, 0);

            var frame = CreateImage(dim.transform, "Frame", new Color(0.35f, 0.05f, 0.05f, 0.95f));
            SetRect(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 760));
            keypadFrame = frame.rectTransform;
            var box = CreateImage(frame.transform, "Box", new Color(0.05f, 0.05f, 0.06f, 1f));
            Stretch(box.rectTransform, 0);
            box.rectTransform.offsetMin = new Vector2(3, 3);
            box.rectTransform.offsetMax = new Vector2(-3, -3);

            var title = CreateText(box.transform, "Title", "保險箱", 40, BloodRed, titleFont);
            SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(480, 60));

            var screen = CreateImage(box.transform, "Screen", new Color(0.01f, 0.02f, 0.015f, 1f));
            SetRect(screen.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(400, 80));
            keypadDisplay = CreateText(screen.transform, "Display", "", 46, PaleText, bodyFont);
            Stretch(keypadDisplay.rectTransform, 0);

            // 3x4 grid: 1-9, clear, 0, confirm
            string[] labels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "清除", "0", "確認" };
            for (int i = 0; i < labels.Length; i++)
            {
                int col = i % 3, row = i / 3;
                Vector2 pos = new Vector2((col - 1) * 130, -240 - row * 105);
                string label = labels[i];
                UnityEngine.Events.UnityAction action;
                if (label == "清除") action = KeypadClear;
                else if (label == "確認") action = KeypadConfirm;
                else
                {
                    int digit = int.Parse(label);
                    action = () => KeypadDigit(digit);
                }
                CreateKeypadButton(box.transform, label, pos, action);
            }

            var close = CreateKeypadButton(box.transform, "離開", new Vector2(0, -680), CloseKeypad);
            close.sizeDelta = new Vector2(380, 70);

            var tip = CreateText(dim.transform, "Tip", "可以用鍵盤數字鍵輸入，Enter 確認，Esc 離開", 24, MistGrey, bodyFont);
            SetRect(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(1200, 40));

            keypadPanel = dim.gameObject;
            keypadPanel.SetActive(false);
        }

        private RectTransform CreateKeypadButton(Transform parent, string label, Vector2 topPosition, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreateImage(parent, label, Color.white);
            SetRect(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), topPosition, new Vector2(115, 90));
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.12f, 0.12f, 0.14f, 1f);
            colors.highlightedColor = new Color(0.35f, 0.06f, 0.06f, 1f);
            colors.selectedColor = new Color(0.12f, 0.12f, 0.14f, 1f);
            colors.pressedColor = new Color(0.2f, 0.03f, 0.03f, 1f);
            button.colors = colors;
            button.onClick.AddListener(onClick);
            var text = CreateText(img.transform, "Label", label, label.Length > 1 ? 30 : 42, PaleText, bodyFont);
            Stretch(text.rectTransform, 0);
            return img.rectTransform;
        }

        private GameObject CreateMenuPanel(Transform parent, string name, Texture2D fogTex, Texture2D vignetteTex)
        {
            var bg = CreateImage(parent, name, new Color(0.015f, 0.018f, 0.025f, 0.96f));
            Stretch(bg.rectTransform, 0);

            // Fog layers drifting across the screen
            for (int i = 0; i < 3; i++)
            {
                var fog = new GameObject("Fog" + i, typeof(RectTransform), typeof(RawImage));
                fog.transform.SetParent(bg.transform, false);
                var raw = fog.GetComponent<RawImage>();
                raw.texture = fogTex;
                raw.color = new Color(MistGrey.r, MistGrey.g, MistGrey.b, 0.10f + i * 0.04f);
                raw.raycastTarget = false;
                SetRect(raw.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, -200 + i * 170), new Vector2(2600, 700));
            }

            // Dark edges
            var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            vignette.transform.SetParent(bg.transform, false);
            var vRaw = vignette.GetComponent<RawImage>();
            vRaw.texture = vignetteTex;
            vRaw.color = Color.black;
            vRaw.raycastTarget = false;
            Stretch(vRaw.rectTransform, 0);

            return bg.gameObject;
        }

        private Text CreateTitleBlock(Transform parent, string title, string subtitle, string story)
        {
            var t = CreateText(parent, "Title", title, 150, BloodRed, titleFont);
            SetRect(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1600, 200));
            AddShadow(t.gameObject, new Color(0, 0, 0, 1f), new Vector2(4, -4));
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0.15f, 0f, 0f, 0.8f);

            var sub = CreateText(parent, "Subtitle", subtitle, 30, MistGrey, bodyFont);
            SetRect(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1600, 50));

            var line = CreateImage(parent, "Line", new Color(0.45f, 0.06f, 0.06f, 0.8f));
            SetRect(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 115), new Vector2(520, 2));

            var s = CreateText(parent, "Story", story, 32, PaleText, bodyFont);
            s.lineSpacing = 1.3f;
            SetRect(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1500, 140));
            AddShadow(s.gameObject, new Color(0, 0, 0, 0.9f));

            return t;
        }

        private void CreateButton(Transform parent, string label, Vector2 position, UnityEngine.Events.UnityAction onClick)
        {
            // Thin red frame
            var frame = CreateImage(parent, label + "Frame", new Color(0.4f, 0.05f, 0.05f, 0.9f));
            SetRect(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(384, 74));

            var img = CreateImage(frame.transform, label, Color.white);
            Stretch(img.rectTransform, 2);
            img.rectTransform.offsetMin = new Vector2(2, 2);
            img.rectTransform.offsetMax = new Vector2(-2, -2);

            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.03f, 0.03f, 0.04f, 1f);
            colors.highlightedColor = new Color(0.32f, 0.04f, 0.04f, 1f);
            colors.selectedColor = new Color(0.03f, 0.03f, 0.04f, 1f);
            colors.pressedColor = new Color(0.18f, 0.02f, 0.02f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.15f;
            button.colors = colors;
            button.onClick.AddListener(onClick);

            var text = CreateText(img.transform, "Label", label, 36, PaleText, bodyFont);
            Stretch(text.rectTransform, 0);
        }

        // Start screen made from Resources/StartScreen.png; the two buttons are hot-spots on the picture
        private GameObject BuildImageStartPanel(Transform parent)
        {
            Texture2D tex = Resources.Load<Texture2D>("StartScreen");
            if (tex == null) return null;

            const float W = 1672f, H = 941f; // size of the original picture (button positions below are in its pixels)
            var bg = CreateImage(parent, "StartPanel", Color.black);
            Stretch(bg.rectTransform, 0);

            var art = new GameObject("Art", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            art.transform.SetParent(bg.transform, false);
            var raw = art.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            var fit = art.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = W / H;

            ImageHotspot(art.transform, new Rect(585, 420, 505, 108), W, H, StartGame);
            ImageHotspot(art.transform, new Rect(612, 577, 448, 96), W, H, ContinueGame);
            return bg.gameObject;
        }

        private void ImageHotspot(Transform parent, Rect px, float w, float h, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreateImage(parent, "Hotspot", Color.white);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(px.x / w, 1f - (px.y + px.height) / h);
            rt.anchorMax = new Vector2((px.x + px.width) / w, 1f - px.y / h);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 0.75f, 0.45f, 0.22f); // warm glow on hover
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.pressedColor = new Color(1f, 0.55f, 0.3f, 0.35f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            button.onClick.AddListener(onClick);
        }

        private void BuildVideoPanel(Transform parent)
        {
            var bg = CreateImage(parent, "VideoPanel", Color.black);
            Stretch(bg.rectTransform, 0);
            var v = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            v.transform.SetParent(bg.transform, false);
            videoImage = v.GetComponent<RawImage>();
            videoImage.raycastTarget = false;
            var fit = v.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1920f / 1086f;
            var skip = CreateText(bg.transform, "Skip", "按任意鍵跳過", 24, MistGrey, bodyFont);
            skip.alignment = TextAnchor.MiddleRight;
            SetRect(skip.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180, 40), new Vector2(320, 40));
            AddShadow(skip.gameObject, Color.black);
            videoPanel = bg.gameObject;
            videoPanel.SetActive(false);
        }

        private void BuildHud(Transform parent)
        {
            var hudRoot = new GameObject("HUD", typeof(RectTransform));
            hudRoot.transform.SetParent(parent, false);
            Stretch((RectTransform)hudRoot.transform, 0);
            hud = hudRoot;

            // Health bar, top right
            var label = CreateText(hud.transform, "HealthLabel", "生命", 30, PaleText, bodyFont);
            label.alignment = TextAnchor.MiddleRight;
            SetRect(label.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-505, -55), new Vector2(120, 44));
            AddShadow(label.gameObject, Color.black);

            var frame = CreateImage(hud.transform, "HealthFrame", new Color(0.35f, 0.05f, 0.05f, 0.9f));
            SetRect(frame.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-250, -55), new Vector2(380, 34));
            var back = CreateImage(frame.transform, "Back", new Color(0.04f, 0.03f, 0.03f, 0.95f));
            Stretch(back.rectTransform, 0);
            back.rectTransform.offsetMin = new Vector2(3, 3);
            back.rectTransform.offsetMax = new Vector2(-3, -3);
            var fill = CreateImage(back.transform, "Fill", new Color(0.75f, 0.08f, 0.06f, 1f));
            healthFill = fill.rectTransform;
            healthFill.anchorMin = Vector2.zero;
            healthFill.anchorMax = Vector2.one;
            healthFill.offsetMin = Vector2.zero;
            healthFill.offsetMax = Vector2.zero;
            healthValue = CreateText(frame.transform, "Value", "", 22, PaleText, bodyFont);
            Stretch(healthValue.rectTransform, 0);
            AddShadow(healthValue.gameObject, Color.black);

            // Countdown clock, top left
            var timerLabel = CreateText(hud.transform, "TimerLabel", "離開大宅剩餘時間", 24, MistGrey, bodyFont);
            timerLabel.alignment = TextAnchor.MiddleLeft;
            SetRect(timerLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(190, -38), new Vector2(320, 36));
            AddShadow(timerLabel.gameObject, Color.black);
            timerText = CreateText(hud.transform, "Timer", "15:00", 64, PaleText, bodyFont);
            timerText.alignment = TextAnchor.MiddleLeft;
            SetRect(timerText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(190, -92), new Vector2(320, 80));
            AddShadow(timerText.gameObject, Color.black, new Vector2(3, -3));

            // Current goal, under the clock
            objectiveText = CreateText(hud.transform, "Objective", "", 30, PaleText, bodyFont);
            objectiveText.alignment = TextAnchor.UpperLeft;
            SetRect(objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(480, -215), new Vector2(900, 90));
            AddShadow(objectiveText.gameObject, Color.black, new Vector2(2, -2));
            if (!string.IsNullOrEmpty(currentObjective)) objectiveText.text = "◆ 目標：" + currentObjective;

            // "按 Q 關閉" while inspecting an object or reading a letter
            closeHintText = CreateText(hud.transform, "CloseHint", "按 Q 關閉", 32, PaleText, bodyFont);
            SetRect(closeHintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(800, 60));
            AddShadow(closeHintText.gameObject, Color.black, new Vector2(2, -2));
            closeHintText.enabled = false;

            // Red flash when hurt
            damageFlash = CreateImage(parent, "DamageFlash", Color.clear);
            Stretch(damageFlash.rectTransform, 0);
            damageFlash.raycastTarget = false;

            hud.SetActive(false);
        }

        private void CollectFogLayers()
        {
            var list = new List<RectTransform>();
            foreach (GameObject panel in new[] { startPanel, endPanel, failPanel })
            {
                foreach (Transform child in panel.transform)
                {
                    if (child.name.StartsWith("Fog")) list.Add((RectTransform)child);
                }
            }
            fogLayers = list.ToArray();
        }

        private Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        private Text CreateText(Transform parent, string name, string content, int size, Color color, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void AddShadow(GameObject go, Color color, Vector2? distance = null)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance ?? new Vector2(2, -2);
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, 0);
            rt.offsetMax = new Vector2(-padding, 0);
        }

        // ---------- Generated textures ----------

        private static Sprite MakeSprite(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        private static Texture2D MakeFogTexture()
        {
            const int w = 256, h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < h; y++)
            {
                float fadeY = Mathf.Sin(Mathf.PI * y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float fadeX = Mathf.Sin(Mathf.PI * x / (w - 1));
                    float n = Mathf.PerlinNoise(x * 0.025f, y * 0.06f) * 0.7f + Mathf.PerlinNoise(x * 0.08f, y * 0.15f) * 0.3f;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n * fadeY * fadeX * 1.6f)));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeVignetteTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - size / 2f) / (size / 2f);
                    float dy = (y - size / 2f) / (size / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 0.95f, (d - 0.35f) / 0.85f)));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeBandTexture()
        {
            const int w = 128, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = Mathf.Sin(Mathf.PI * x / (w - 1));
                    float fy = Mathf.Sin(Mathf.PI * y / (h - 1));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(fx, 0.6f) * Mathf.Pow(fy, 0.8f)));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
