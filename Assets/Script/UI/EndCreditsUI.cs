using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MenakSopal.UI
{
    /// <summary>
    /// Credit line data structure that allows individual line customization.
    /// </summary>
    [System.Serializable]
    public class CreditLine
    {
        [TextArea(1, 4)]
        [Tooltip("The text content for this line (supports TextMeshPro rich text tags).")]
        public string text = "";

        [Tooltip("Custom font size for this line. Set to 0 to use the global Default Font Size.")]
        public float fontSize = 0f;

        [Tooltip("Custom text color for this line.")]
        public Color textColor = Color.white;

        [Tooltip("Font style (Normal, Bold, Italic, Underline, etc.).")]
        public FontStyles fontStyle = FontStyles.Normal;

        [Tooltip("Horizontal text alignment for this line.")]
        public TextAlignmentOptions alignment = TextAlignmentOptions.Center;

        [Tooltip("Extra vertical spacing in pixels below this line.")]
        public float extraSpacingBelow = 12f;

        public CreditLine() { }

        public CreditLine(string text, float fontSize = 0f, FontStyles fontStyle = FontStyles.Normal, float spacing = 12f)
        {
            this.text = text;
            this.fontSize = fontSize;
            this.fontStyle = fontStyle;
            this.extraSpacingBelow = spacing;
            this.textColor = Color.white;
            this.alignment = TextAlignmentOptions.Center;
        }
    }

    /// <summary>
    /// Displays rolling movie-style end credits in Unity UI.
    /// - Configurable line-by-line text and font sizes.
    /// - Smooth upward scrolling with fast-forward and skip controls.
    /// - Automatically calculates layout and triggers a completion event.
    /// - Reveals a 'Kembali' button when all lines have finished scrolling.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class EndCreditsUI : MonoBehaviour
    {
        [Header("UI Rect References")]
        [Tooltip("The moving container holding all credit line text items. If null, will look for a child named 'Content' or create one.")]
        [SerializeField] private RectTransform contentContainer;

        [Tooltip("The viewport boundary or mask. If null, defaults to this RectTransform or parent canvas rect.")]
        [SerializeField] private RectTransform viewportRect;

        [Tooltip("Optional TextMeshProUGUI prefab. If null, text objects will be created automatically at runtime.")]
        [SerializeField] private TextMeshProUGUI textTemplatePrefab;

        [Header("Layout & Sizing")]
        [Tooltip("Target width of the credits container in pixels. If set to 0, it will automatically match the screen/viewport width.")]
        public float customContentWidth = 0f;

        [Tooltip("Horizontal padding (left & right) inside the content container in pixels.")]
        public float horizontalPadding = 40f;

        [Tooltip("Wrap text if it reaches the container boundary.")]
        public bool wordWrap = true;

        [Header("Default Font & Text Settings")]
        [Tooltip("Default font asset used for credit lines if none specified.")]
        public TMP_FontAsset defaultFont;

        [Tooltip("Default font size (used when line fontSize is 0).")]
        public float defaultFontSize = 32f;

        [Tooltip("Default text color for credit lines.")]
        public Color defaultTextColor = Color.white;

        [Tooltip("Default horizontal alignment for text lines.")]
        public TextAlignmentOptions defaultAlignment = TextAlignmentOptions.Center;

        [Header("Credit Content (Line by Line)")]
        [Tooltip("List of credit lines. Each line can have its own text, font size, style, color, and spacing.")]
        [SerializeField] private List<CreditLine> creditLines = new List<CreditLine>();

        [Header("Scroll Movement Settings")]
        [Tooltip("Speed of scrolling in pixels per second.")]
        public float scrollSpeed = 60f;

        [Tooltip("Delay in seconds before the credits begin to roll.")]
        public float startDelay = 1.0f;

        [Tooltip("Extra spacing (pixels) below the viewport before the first line enters the screen.")]
        public float startPadding = 40f;

        [Tooltip("Extra spacing (pixels) above the viewport after the last line exits before credits end.")]
        public float endPadding = 60f;

        [Tooltip("Should scrolling use unscaled time (scrolls even if game is paused)?")]
        public bool useUnscaledTime = true;

        [Tooltip("Start scrolling automatically when enabled.")]
        public bool autoStart = true;

        [Header("Controls & Fast Forward")]
        [Tooltip("Allow the player to speed up scrolling by holding a key or clicking.")]
        public bool allowFastForward = true;

        [Tooltip("Speed multiplier while fast-forwarding.")]
        public float fastForwardMultiplier = 3.5f;

        [Tooltip("Key held down to fast-forward.")]
        public KeyCode fastForwardKey = KeyCode.Space;

        [Tooltip("Allow fast-forwarding by holding left mouse button / screen touch.")]
        public bool fastForwardOnPointerHold = true;

        [Tooltip("Allow skipping straight to the end.")]
        public bool allowSkip = true;

        [Tooltip("Key pressed to skip credits.")]
        public KeyCode skipKey = KeyCode.Escape;

        [Header("Kembali (Return) Button")]
        [Tooltip("The 'Kembali' button GameObject that will be shown when credits complete.")]
        public GameObject kembaliButton;

        [Tooltip("Smoothly fade in the Kembali button using CanvasGroup (if present or added).")]
        public bool fadeInKembaliButton = true;

        [Tooltip("Duration of the fade-in animation for the Kembali button in seconds.")]
        public float kembaliFadeDuration = 1.0f;

        [Tooltip("Optional scene name to load when the Kembali button is clicked.")]
        public string sceneToLoadOnKembali = "MainMenu";

        [Tooltip("If true, automatically hooks the Kembali button's onClick to load sceneToLoadOnKembali.")]
        public bool autoHandleKembaliClick = false;

        [Header("Last Line Behavior")]
        [Tooltip("If true, the last credit line will stop and stay in the middle of the screen instead of scrolling off.")]
        public bool stopLastLineInCenter = true;

        [Tooltip("Vertical offset from the exact screen center for the last line (positive = higher, negative = lower).")]
        public float lastLineCenterOffsetY = 0f;

        [Tooltip("Ensure all previous lines scroll completely off the top of the screen before the last line reaches the center.")]
        public bool ensurePreviousLinesExitScreen = true;

        [Tooltip("Extra spacing in pixels before the last line. If 'ensurePreviousLinesExitScreen' is true, this will automatically be adjusted so previous lines exit the screen.")]
        public float spacingBeforeLastLine = 300f;

        [Tooltip("Delay in seconds after the last line reaches the center before showing the Kembali button.")]
        public float delayBeforeKembali = 0.8f;

        [Header("Listeners & Events")]
        [Tooltip("Event invoked when all credit lines have scrolled past the screen (or when the last line reaches center).")]
        public UnityEvent onCreditsFinished;

        /// <summary>
        /// C# Action event fired when credits finish scrolling.
        /// </summary>
        public event System.Action OnCreditsComplete;

        [Header("Quick Bulk Import Tool")]
        [TextArea(3, 8)]
        [Tooltip("Paste multi-line text here, then right-click component header -> 'Import Raw Text to Credit Lines'. Lines starting with '#' become bold titles.")]
        [SerializeField] private string rawTextBulkImport = "";

        // Private Runtime State
        private bool isRolling = false;
        private bool isFinished = false;
        private float currentY = 0f;
        private float startY = 0f;
        private float endY = 0f;
        private List<GameObject> spawnedItems = new List<GameObject>();
        private Coroutine rollCoroutine;
        private Coroutine fadeCoroutine;
        private Coroutine finishCoroutine;

        // Public Properties
        public bool IsRolling => isRolling;
        public bool IsFinished => isFinished;

        private void Awake()
        {
            // Ensure Kembali button is hidden initially
            if (kembaliButton != null)
            {
                CanvasGroup cg = kembaliButton.GetComponent<CanvasGroup>();
                if (fadeInKembaliButton && cg == null)
                {
                    cg = kembaliButton.AddComponent<CanvasGroup>();
                }

                if (cg != null)
                {
                    cg.alpha = 0f;
                    cg.interactable = false;
                    cg.blocksRaycasts = false;
                }

                kembaliButton.SetActive(false);

                // Auto hook button click if enabled
                if (autoHandleKembaliClick)
                {
                    Button btn = kembaliButton.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.onClick.RemoveListener(OnKembaliButtonClicked);
                        btn.onClick.AddListener(OnKembaliButtonClicked);
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (autoStart)
            {
                StartCredits();
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            isRolling = false;
        }

        private void Update()
        {
            if (!isRolling || isFinished) return;

            // Handle Skip input
            if (allowSkip && Input.GetKeyDown(skipKey))
            {
                SkipToEnd();
                return;
            }

            // Determine if fast-forwarding is active
            bool isFastForwarding = false;
            if (allowFastForward)
            {
                if (Input.GetKey(fastForwardKey))
                {
                    isFastForwarding = true;
                }
                else if (fastForwardOnPointerHold && (Input.GetMouseButton(0) || Input.touchCount > 0))
                {
                    isFastForwarding = true;
                }
            }

            // Calculate movement step
            float speed = isFastForwarding ? (scrollSpeed * fastForwardMultiplier) : scrollSpeed;
            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

            currentY += speed * dt;

            // Check completion condition
            if (currentY >= endY)
            {
                currentY = endY;
                contentContainer.anchoredPosition = new Vector2(0f, currentY);
                FinishCredits();
            }
            else
            {
                contentContainer.anchoredPosition = new Vector2(0f, currentY);
            }
        }

        /// <summary>
        /// Begins or restarts the credit roll.
        /// </summary>
        public void StartCredits()
        {
            if (rollCoroutine != null)
            {
                StopCoroutine(rollCoroutine);
            }

            rollCoroutine = StartCoroutine(StartCreditsRoutine());
        }

        private IEnumerator StartCreditsRoutine()
        {
            isRolling = false;
            isFinished = false;

            // Ensure containers and viewport are ready
            SetupContainers();

            // Populate text items in the UI container
            BuildCreditLineItems();

            // Explicitly set width to prevent zero/narrow width issues
            float targetWidth = customContentWidth > 0f ? customContentWidth : GetViewportWidth();
            contentContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);

            // Force layout rebuild to get precise content height
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);

            // Wait one frame to ensure UI elements are rendered and layout is fully resolved
            yield return null;

            targetWidth = customContentWidth > 0f ? customContentWidth : GetViewportWidth();
            contentContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);

            CalculateScrollBounds();

            // Position at starting offset (below viewport)
            currentY = startY;
            contentContainer.anchoredPosition = new Vector2(0f, currentY);

            // Optional delay before rolling begins
            if (startDelay > 0f)
            {
                if (useUnscaledTime)
                {
                    yield return new WaitForSecondsRealtime(startDelay);
                }
                else
                {
                    yield return new WaitForSeconds(startDelay);
                }
            }

            isRolling = true;
        }

        /// <summary>
        /// Instantly skips the rolling animation to the end and triggers completion.
        /// </summary>
        public void SkipToEnd()
        {
            if (isFinished) return;

            if (rollCoroutine != null)
            {
                StopCoroutine(rollCoroutine);
                rollCoroutine = null;
            }

            if (finishCoroutine != null)
            {
                StopCoroutine(finishCoroutine);
                finishCoroutine = null;
            }

            isRolling = false;
            isFinished = true;

            currentY = endY;
            if (contentContainer != null)
            {
                contentContainer.anchoredPosition = new Vector2(0f, currentY);
            }

            ShowKembaliButton();
            onCreditsFinished?.Invoke();
            OnCreditsComplete?.Invoke();
        }

        /// <summary>
        /// Called when the credits have reached the end limit (either off-screen or stopped in center).
        /// </summary>
        private void FinishCredits()
        {
            if (isFinished) return;

            isRolling = false;
            isFinished = true;

            // Ensure exact snap to end position
            if (contentContainer != null)
            {
                contentContainer.anchoredPosition = new Vector2(0f, endY);
            }

            if (finishCoroutine != null) StopCoroutine(finishCoroutine);
            finishCoroutine = StartCoroutine(FinishCreditsRoutine());
        }

        private IEnumerator FinishCreditsRoutine()
        {
            // Optional delay after stopping before showing the Kembali button
            if (delayBeforeKembali > 0f)
            {
                if (useUnscaledTime)
                {
                    yield return new WaitForSecondsRealtime(delayBeforeKembali);
                }
                else
                {
                    yield return new WaitForSeconds(delayBeforeKembali);
                }
            }

            ShowKembaliButton();

            // Invoke event listeners
            onCreditsFinished?.Invoke();
            OnCreditsComplete?.Invoke();
        }

        private void ShowKembaliButton()
        {
            if (kembaliButton == null) return;

            kembaliButton.SetActive(true);

            CanvasGroup cg = kembaliButton.GetComponent<CanvasGroup>();
            if (fadeInKembaliButton && cg != null)
            {
                if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
                fadeCoroutine = StartCoroutine(FadeInCanvasGroup(cg, kembaliFadeDuration));
            }
            else if (cg != null)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }

        private IEnumerator FadeInCanvasGroup(CanvasGroup cg, float duration)
        {
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += dt;
                cg.alpha = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }

            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;
        }

        /// <summary>
        /// Default handler when Kembali button is clicked.
        /// </summary>
        public void OnKembaliButtonClicked()
        {
            if (!string.IsNullOrEmpty(sceneToLoadOnKembali))
            {
                SceneManager.LoadScene(sceneToLoadOnKembali);
            }
        }

        /// <summary>
        /// Ensures contentContainer, viewportRect, and layout groups are properly configured.
        /// </summary>
        private void SetupContainers()
        {
            if (viewportRect == null)
            {
                viewportRect = transform as RectTransform;
            }

            if (contentContainer == null)
            {
                Transform existing = transform.Find("Content");
                if (existing != null)
                {
                    contentContainer = existing as RectTransform;
                }
                else
                {
                    GameObject containerObj = new GameObject("CreditsContent", typeof(RectTransform));
                    containerObj.transform.SetParent(transform, false);
                    contentContainer = containerObj.GetComponent<RectTransform>();
                }
            }

            // Determine target width (auto or custom)
            float targetWidth = customContentWidth > 0f ? customContentWidth : GetViewportWidth();

            // Normalize content container anchor and pivot to center for clean symmetrical math
            contentContainer.anchorMin = new Vector2(0.5f, 0.5f);
            contentContainer.anchorMax = new Vector2(0.5f, 0.5f);
            contentContainer.pivot = new Vector2(0.5f, 0.5f);
            contentContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);

            // Configure VerticalLayoutGroup
            VerticalLayoutGroup layout = contentContainer.GetComponent<VerticalLayoutGroup>();
            if (layout == null)
            {
                layout = contentContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            }

            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 8f;
            layout.padding.left = Mathf.RoundToInt(horizontalPadding);
            layout.padding.right = Mathf.RoundToInt(horizontalPadding);

            // Configure ContentSizeFitter
            ContentSizeFitter fitter = contentContainer.GetComponent<ContentSizeFitter>();
            if (fitter == null)
            {
                fitter = contentContainer.gameObject.AddComponent<ContentSizeFitter>();
            }

            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        /// <summary>
        /// Instantiates TextMeshProUGUI line items based on creditLines list.
        /// </summary>
        private void BuildCreditLineItems()
        {
            // Clear previous items
            foreach (GameObject obj in spawnedItems)
            {
                if (obj != null)
                {
                    Destroy(obj);
                }
            }
            spawnedItems.Clear();

            // Provide default example lines if list is empty
            if (creditLines == null || creditLines.Count == 0)
            {
                PopulateSampleLines();
            }

            for (int i = 0; i < creditLines.Count; i++)
            {
                CreditLine line = creditLines[i];
                TextMeshProUGUI tmpText;

                if (textTemplatePrefab != null)
                {
                    tmpText = Instantiate(textTemplatePrefab, contentContainer);
                }
                else
                {
                    GameObject itemObj = new GameObject($"Line_{i:D2}", typeof(RectTransform), typeof(TextMeshProUGUI));
                    itemObj.transform.SetParent(contentContainer, false);
                    tmpText = itemObj.GetComponent<TextMeshProUGUI>();
                }

                RectTransform rect = tmpText.rectTransform;
                rect.pivot = new Vector2(0.5f, 0.5f);

                tmpText.gameObject.SetActive(true);

                // Apply text and typography settings
                tmpText.text = line.text;
                tmpText.fontSize = line.fontSize > 0 ? line.fontSize : defaultFontSize;
                tmpText.color = line.textColor != default ? line.textColor : defaultTextColor;
                tmpText.fontStyle = line.fontStyle;
                tmpText.alignment = line.alignment != 0 ? line.alignment : defaultAlignment;
                tmpText.enableWordWrapping = wordWrap;
                tmpText.overflowMode = TextOverflowModes.Overflow;

                if (defaultFont != null)
                {
                    tmpText.font = defaultFont;
                }

                // Extra bottom spacing logic
                float bottomSpacing = line.extraSpacingBelow;

                // If stopping the last line in the middle, ensure previous lines scroll off before the last line reaches center
                if (stopLastLineInCenter && i == creditLines.Count - 2)
                {
                    float vHeight = GetViewportHeight();
                    float gapNeeded = ensurePreviousLinesExitScreen ? Mathf.Max(spacingBeforeLastLine, vHeight * 0.6f) : spacingBeforeLastLine;
                    bottomSpacing = Mathf.Max(bottomSpacing, gapNeeded);
                }

                if (bottomSpacing > 0f)
                {
                    tmpText.margin = new Vector4(0f, 0f, 0f, bottomSpacing);
                }

                spawnedItems.Add(tmpText.gameObject);
            }
        }

        /// <summary>
        /// Calculates the start Y and end Y scroll limits based on viewport and content height.
        /// </summary>
        private void CalculateScrollBounds()
        {
            float vHeight = GetViewportHeight();
            float cHeight = contentContainer != null ? contentContainer.rect.height : 0f;

            // When pivot is (0.5, 0.5):
            // Center is at anchoredPosition.y
            // Top of content is at: anchoredPosition.y + cHeight / 2
            // Bottom of content is at: anchoredPosition.y - cHeight / 2
            // Viewport bottom is at: -vHeight / 2
            // Viewport top is at: +vHeight / 2

            // Start: Top of content is right below bottom of viewport
            startY = -(vHeight * 0.5f + cHeight * 0.5f + startPadding);

            if (stopLastLineInCenter && spawnedItems.Count > 0)
            {
                RectTransform lastItemRect = spawnedItems[spawnedItems.Count - 1].GetComponent<RectTransform>();
                // In contentContainer space (pivot 0.5, 0.5), lastItemRect.localPosition.y is the position of the last line.
                // When contentContainer.anchoredPosition.y + lastItemRect.localPosition.y == lastLineCenterOffsetY,
                // the last line is placed exactly in the middle (or with custom offset) of the screen/viewport!
                endY = -lastItemRect.localPosition.y + lastLineCenterOffsetY;
            }
            else
            {
                // End: Bottom of content is above top of viewport
                endY = (vHeight * 0.5f + cHeight * 0.5f + endPadding);
            }
        }

        /// <summary>
        /// Dynamically adds a new line to the credits list.
        /// </summary>
        public void AddLine(string text, float fontSize = 0f, FontStyles fontStyle = FontStyles.Normal, float spacing = 12f)
        {
            creditLines.Add(new CreditLine(text, fontSize, fontStyle, spacing));
        }

        /// <summary>
        /// Replaces all lines with a new collection.
        /// </summary>
        public void SetCreditLines(IEnumerable<CreditLine> lines)
        {
            creditLines.Clear();
            if (lines != null)
            {
                creditLines.AddRange(lines);
            }
        }

        private void PopulateSampleLines()
        {
            creditLines = new List<CreditLine>
            {
                new CreditLine("MENAK SOPAL", 50f, FontStyles.Bold, 30f),
                new CreditLine("— THE LEGEND OF TRENGGALEK —", 26f, FontStyles.Italic, 60f),

                new CreditLine("CREATED & DEVELOPED BY", 28f, FontStyles.Bold, 15f),
                new CreditLine("Game Development Team", 34f, FontStyles.Normal, 50f),

                new CreditLine("DIRECTOR & STORY", 28f, FontStyles.Bold, 15f),
                new CreditLine("Nama Sutradara / Penulis", 34f, FontStyles.Normal, 50f),

                new CreditLine("PROGRAMMING", 28f, FontStyles.Bold, 15f),
                new CreditLine("Lead Programmer\nGameplay Programmer\nUI & Systems Programmer", 32f, FontStyles.Normal, 50f),

                new CreditLine("2D / 3D ART & ANIMATION", 28f, FontStyles.Bold, 15f),
                new CreditLine("Lead Artist\nEnvironment Artist\nCharacter Animator", 32f, FontStyles.Normal, 50f),

                new CreditLine("MUSIC & SOUND DESIGN", 28f, FontStyles.Bold, 15f),
                new CreditLine("Audio Composer\nSound Effects Designer", 32f, FontStyles.Normal, 60f),

                new CreditLine("SPECIAL THANKS", 30f, FontStyles.Bold, 15f),
                new CreditLine("Kabupaten Trenggalek\nFamily & Friends\nAll Players who supported this journey", 30f, FontStyles.Normal, 80f),

                new CreditLine("TERIMA KASIH TELAH BERMAIN", 36f, FontStyles.Bold, 30f)
            };
        }

        #region Context Menu Editor Tools

        [ContextMenu("Import Raw Text to Credit Lines")]
        public void ImportRawTextToCreditLines()
        {
            if (string.IsNullOrWhiteSpace(rawTextBulkImport))
            {
                Debug.LogWarning("[EndCreditsUI] rawTextBulkImport is empty. Paste some text first!");
                return;
            }

            creditLines.Clear();
            string[] rawLines = rawTextBulkImport.Split(new[] { "\r\n", "\r", "\n" }, System.StringSplitOptions.None);

            foreach (string raw in rawLines)
            {
                string trimmed = raw.Trim();

                if (string.IsNullOrEmpty(trimmed))
                {
                    // Empty line acts as vertical space
                    creditLines.Add(new CreditLine("", 20f, FontStyles.Normal, 30f));
                }
                else if (trimmed.StartsWith("#"))
                {
                    // Line starting with # is treated as Header
                    string headerText = trimmed.TrimStart('#').Trim();
                    creditLines.Add(new CreditLine(headerText, defaultFontSize * 1.35f, FontStyles.Bold, 20f));
                }
                else if (trimmed.StartsWith("-") || trimmed.StartsWith("•"))
                {
                    // Bullet or subtitle
                    creditLines.Add(new CreditLine(trimmed, defaultFontSize * 0.9f, FontStyles.Normal, 12f));
                }
                else
                {
                    // Normal line
                    creditLines.Add(new CreditLine(trimmed, defaultFontSize, FontStyles.Normal, 14f));
                }
            }

            Debug.Log($"[EndCreditsUI] Successfully imported {creditLines.Count} credit lines!");
        }

        [ContextMenu("Preview / Build UI In Editor")]
        public void PreviewBuildInEditor()
        {
            SetupContainers();
            BuildCreditLineItems();
            float targetWidth = customContentWidth > 0f ? customContentWidth : GetViewportWidth();
            contentContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);
            CalculateScrollBounds();
            contentContainer.anchoredPosition = new Vector2(0f, 0f);
            Debug.Log($"[EndCreditsUI] Preview built! Container size: {contentContainer.rect.width}x{contentContainer.rect.height}");
        }

        [ContextMenu("Test - Skip to End (Play Mode)")]
        private void ContextSkipToEnd()
        {
            if (Application.isPlaying)
            {
                SkipToEnd();
            }
            else
            {
                Debug.LogWarning("[EndCreditsUI] Must be in Play Mode to test Skip to End.");
            }
        }

        #endregion

        /// <summary>
        /// Safely resolves the viewport width even before Canvas layout pass.
        /// </summary>
        public float GetViewportWidth()
        {
            if (viewportRect != null && viewportRect.rect.width > 20f)
            {
                return viewportRect.rect.width;
            }

            RectTransform myRect = transform as RectTransform;
            if (myRect != null && myRect.rect.width > 20f)
            {
                return myRect.rect.width;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                RectTransform canvasRect = canvas.GetComponent<RectTransform>();
                if (canvasRect != null && canvasRect.rect.width > 20f)
                {
                    return canvasRect.rect.width;
                }
            }

            return Screen.width > 0 ? Screen.width : 1920f;
        }

        /// <summary>
        /// Safely resolves the viewport height even before Canvas layout pass.
        /// </summary>
        public float GetViewportHeight()
        {
            if (viewportRect != null && viewportRect.rect.height > 20f)
            {
                return viewportRect.rect.height;
            }

            RectTransform myRect = transform as RectTransform;
            if (myRect != null && myRect.rect.height > 20f)
            {
                return myRect.rect.height;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                RectTransform canvasRect = canvas.GetComponent<RectTransform>();
                if (canvasRect != null && canvasRect.rect.height > 20f)
                {
                    return canvasRect.rect.height;
                }
            }

            return Screen.height > 0 ? Screen.height : 1080f;
        }

        private void OnValidate()
        {
            if (contentContainer != null)
            {
                float targetWidth = customContentWidth > 0f ? customContentWidth : GetViewportWidth();
                contentContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
            }
        }
    }
}
