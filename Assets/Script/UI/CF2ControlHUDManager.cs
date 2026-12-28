using System;
using System.Collections.Generic;
using ControlFreak2;
using ControlFreak2.Internal;
using MenakSopal.Cutscenes;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MenakSopal.UI
{
    /// <summary>
    /// Persistent runtime controller for Control Freak 2 touch HUD:
    /// 1. Hides/shows the active InputRig's touch controls based on combined live game state
    ///    (pause, settings, cutscene, dialogue, monologue, loading) with immediate reset on hide.
    /// 2. Switches the Action/Attack touch button(s) when fight mode (can_attack) toggles,
    ///    supporting both dual-button rigs (SceneAwal) and single-button fallback rigs (SpiritualPlane).
    /// 3. Optional safety guard to normalize high CF2 Canvas sortingOrder values below UI overlays.
    /// </summary>
    public class CF2ControlHUDManager : MonoBehaviour
    {
        public static CF2ControlHUDManager Instance { get; private set; }

        [Header("Fight Mode")]
        [SerializeField] private string fightModeFlag = "can_attack";
        [SerializeField] private KeyCode actionKeyBinding = KeyCode.E;
        [SerializeField] private KeyCode attackKeyBinding = KeyCode.Mouse0;

        [Header("Visibility Gates")]
        [Tooltip("Hide CF2 touch controls while NPCInteractionSystem or InkStoryManager dialogue is open/animating.")]
        [SerializeField] private bool hideDuringDialogue = true;

        [Tooltip("Hide CF2 touch controls during standalone MonologueSystem display. " +
                 "MonologueSystem wires UI continueButton/endButton onClick handlers for touch advance; " +
                 "disable this only if a scene runs standalone monologues without UI buttons.")]
        [SerializeField] private bool hideDuringMonologue = true;

        [Tooltip("Hide CF2 touch controls while LoadingManager's loading canvas is active.")]
        [SerializeField] private bool hideDuringLoading = true;

        [Header("Canvas Sorting Safety Guard")]
        [Tooltip("If the active CF2 rig's Canvas sortingOrder is >= threshold, lower it to targetSortingOrder " +
                 "so it stays below PauseCanvas (2), LoadingCanvas (2), and FadeCanvas (1).")]
        [SerializeField] private bool normalizeHighSortingOrder = true;
        [SerializeField] private int sortingOrderNormalizeThreshold = 100;
        [SerializeField] private int targetSortingOrder = 0;

        [Header("Fallback Sprites (Single-Button Mode)")]
        [SerializeField] private CF2ControlHUDConfig config;
        [SerializeField] private Sprite fallbackActionSprite;
        [SerializeField] private Sprite fallbackAttackSprite;

        private const string ConfigResourcePath = "CF2ControlHUDConfig";

        private static readonly string[] ActionButtonExactNames =
        {
            "button_aksi",
            "btnaksi",
            "button_action",
            "action"
        };

        private static readonly string[] AttackButtonExactNames =
        {
            "button_serang",
            "btnserang",
            "button_attack",
            "attack"
        };

        private InputRig boundRig;
        private TouchButton actionButton;
        private TouchButton attackButton;
        private bool hasDualButtons;
        private Sprite capturedInitialActionSprite;

        private bool? lastHudVisible;
        private bool? lastFightMode;
        private bool rigJustBound;

        private NPCInteractionSystem subscribedNpcSystem;
        private MonologueSystem subscribedMonologueSystem;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;

            CF2ControlHUDManager existing = FindObjectOfType<CF2ControlHUDManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            GameObject go = new GameObject(nameof(CF2ControlHUDManager));
            DontDestroyOnLoad(go);
            go.AddComponent<CF2ControlHUDManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureConfigLoaded();
        }

        private void OnEnable()
        {
            SubscribeGlobalEvents();
            EnsureInstanceEventSubscriptions();
            BindRig(CF2Input.activeRig);
            EvaluateAndApplyState(force: true);
        }

        private void OnDisable()
        {
            UnsubscribeGlobalEvents();
            UnsubscribeInstanceEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                UnsubscribeGlobalEvents();
                UnsubscribeInstanceEvents();
                Instance = null;
            }
        }

        private void Update()
        {
            EnsureInstanceEventSubscriptions();

            InputRig currentRig = CF2Input.activeRig;
            if (currentRig != boundRig)
            {
                BindRig(currentRig);
            }

            if (boundRig == null) return;

            EvaluateAndApplyState(force: false);
        }

        private void SubscribeGlobalEvents()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;

            CutsceneEvents.OnCutsceneStarted += HandleCutsceneChanged;
            CutsceneEvents.OnCutsceneCompleted += HandleCutsceneChanged;
            CutsceneEvents.OnCutsceneSkipped += HandleCutsceneChanged;

            PauseMenuManager.OnPauseStateChanged += HandlePauseStateChanged;

            DialogueEvents.OnDialogueStarted += HandleInkDialogueChanged;
            DialogueEvents.OnDialogueEnded += HandleInkDialogueChanged;

            FlagEvents.OnFlagAdded += HandleFlagChanged;
            FlagEvents.OnFlagRemoved += HandleFlagChanged;
            FlagEvents.OnFlagsLoaded += HandleFlagsLoaded;
            FlagEvents.OnFlagsCleared += HandleFlagsCleared;
        }

        private void UnsubscribeGlobalEvents()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            CutsceneEvents.OnCutsceneStarted -= HandleCutsceneChanged;
            CutsceneEvents.OnCutsceneCompleted -= HandleCutsceneChanged;
            CutsceneEvents.OnCutsceneSkipped -= HandleCutsceneChanged;

            PauseMenuManager.OnPauseStateChanged -= HandlePauseStateChanged;

            DialogueEvents.OnDialogueStarted -= HandleInkDialogueChanged;
            DialogueEvents.OnDialogueEnded -= HandleInkDialogueChanged;

            FlagEvents.OnFlagAdded -= HandleFlagChanged;
            FlagEvents.OnFlagRemoved -= HandleFlagChanged;
            FlagEvents.OnFlagsLoaded -= HandleFlagsLoaded;
            FlagEvents.OnFlagsCleared -= HandleFlagsCleared;
        }

        private void EnsureInstanceEventSubscriptions()
        {
            NPCInteractionSystem currentNpc = NPCInteractionSystem.Instance;
            if (currentNpc != subscribedNpcSystem)
            {
                if (subscribedNpcSystem != null)
                {
                    subscribedNpcSystem.OnDialogueStart -= HandleNpcDialogueChanged;
                    subscribedNpcSystem.OnDialogueEnd -= HandleNpcDialogueChanged;
                }

                subscribedNpcSystem = currentNpc;

                if (subscribedNpcSystem != null)
                {
                    subscribedNpcSystem.OnDialogueStart += HandleNpcDialogueChanged;
                    subscribedNpcSystem.OnDialogueEnd += HandleNpcDialogueChanged;
                }
            }

            MonologueSystem currentMonologue = MonologueSystem.Instance;
            if (currentMonologue != subscribedMonologueSystem)
            {
                if (subscribedMonologueSystem != null)
                {
                    subscribedMonologueSystem.OnMonologueStarted -= HandleMonologueChanged;
                    subscribedMonologueSystem.OnMonologueEnded -= HandleMonologueChanged;
                }

                subscribedMonologueSystem = currentMonologue;

                if (subscribedMonologueSystem != null)
                {
                    subscribedMonologueSystem.OnMonologueStarted += HandleMonologueChanged;
                    subscribedMonologueSystem.OnMonologueEnded += HandleMonologueChanged;
                }
            }
        }

        private void UnsubscribeInstanceEvents()
        {
            if (subscribedNpcSystem != null)
            {
                subscribedNpcSystem.OnDialogueStart -= HandleNpcDialogueChanged;
                subscribedNpcSystem.OnDialogueEnd -= HandleNpcDialogueChanged;
                subscribedNpcSystem = null;
            }

            if (subscribedMonologueSystem != null)
            {
                subscribedMonologueSystem.OnMonologueStarted -= HandleMonologueChanged;
                subscribedMonologueSystem.OnMonologueEnded -= HandleMonologueChanged;
                subscribedMonologueSystem = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInstanceEventSubscriptions();
            BindRig(CF2Input.activeRig);
            EvaluateAndApplyState(force: true);
        }

        private void HandleCutsceneChanged(CutsceneData data)
        {
            EvaluateAndApplyState(force: false);
        }

        private void HandlePauseStateChanged(bool isPaused)
        {
            EvaluateAndApplyState(force: false);
        }

        private void HandleInkDialogueChanged(string storyId, NPC npc)
        {
            EvaluateAndApplyState(force: false);
        }

        private void HandleNpcDialogueChanged(NPC npc)
        {
            EvaluateAndApplyState(force: false);
        }

        private void HandleMonologueChanged(MonologueEntry entry)
        {
            EvaluateAndApplyState(force: false);
        }

        private void HandleFlagChanged(string flag)
        {
            if (string.Equals(flag, fightModeFlag, StringComparison.Ordinal))
            {
                EvaluateAndApplyState(force: false);
            }
        }

        private void HandleFlagsLoaded(List<string> flags)
        {
            EvaluateAndApplyState(force: true);
        }

        private void HandleFlagsCleared()
        {
            EvaluateAndApplyState(force: true);
        }

        private void EnsureConfigLoaded()
        {
            if (config == null)
            {
                config = Resources.Load<CF2ControlHUDConfig>(ConfigResourcePath);
            }

            if (config != null)
            {
                if (fallbackActionSprite == null) fallbackActionSprite = config.actionSprite;
                if (fallbackAttackSprite == null) fallbackAttackSprite = config.attackSprite;
            }
        }

        private void BindRig(InputRig rig)
        {
            boundRig = rig;
            actionButton = null;
            attackButton = null;
            hasDualButtons = false;
            capturedInitialActionSprite = null;
            lastHudVisible = null;
            lastFightMode = null;
            rigJustBound = true;

            if (boundRig == null) return;

            EnsureConfigLoaded();

            if (normalizeHighSortingOrder)
            {
                NormalizeRigCanvasSorting(boundRig);
            }

            DiscoverButtons(boundRig);
            CaptureInitialActionSprite();
        }

        private void NormalizeRigCanvasSorting(InputRig rig)
        {
            Canvas[] canvases = rig.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas != null && canvas.sortingOrder >= sortingOrderNormalizeThreshold)
                {
                    canvas.sortingOrder = targetSortingOrder;
                }
            }
        }

        private void DiscoverButtons(InputRig rig)
        {
            // includeInactive=true is critical so initially inactive buttons (e.g. button_serang) are discovered.
            TouchButton[] buttons = rig.GetComponentsInChildren<TouchButton>(true);

            for (int i = 0; i < buttons.Length; i++)
            {
                TouchButton btn = buttons[i];
                if (btn == null) continue;

                string normalizedName = btn.gameObject.name.Trim().ToLowerInvariant();

                if (actionButton == null && MatchesAnyName(normalizedName, ActionButtonExactNames))
                {
                    actionButton = btn;
                }
                else if (attackButton == null && MatchesAnyName(normalizedName, AttackButtonExactNames))
                {
                    attackButton = btn;
                }
            }

            hasDualButtons = actionButton != null && attackButton != null;
        }

        private static bool MatchesAnyName(string normalizedName, string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (normalizedName == candidates[i])
                    return true;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].Length >= 6 && normalizedName.Contains(candidates[i]))
                    return true;
            }

            return false;
        }

        private void CaptureInitialActionSprite()
        {
            if (actionButton == null) return;

            TouchButtonSpriteAnimator animator = actionButton.GetComponentInChildren<TouchButtonSpriteAnimator>(true);
            if (animator != null && animator.spriteNeutral != null && animator.spriteNeutral.sprite != null)
            {
                capturedInitialActionSprite = animator.spriteNeutral.sprite;
                return;
            }

            Image img = actionButton.GetComponentInChildren<Image>(true);
            if (img != null && img.sprite != null)
            {
                capturedInitialActionSprite = img.sprite;
            }
        }

        private void EvaluateAndApplyState(bool force)
        {
            if (boundRig == null) return;

            bool shouldShow = !ShouldHideHUD();
            bool inFightMode = FlagManager.HasGameFlag(fightModeFlag);

            bool visibilityChanged = force || !lastHudVisible.HasValue || lastHudVisible.Value != shouldShow;
            bool fightModeChanged = force || !lastFightMode.HasValue || lastFightMode.Value != inFightMode;

            if (visibilityChanged)
            {
                if (!shouldShow)
                {
                    boundRig.ResetState();
                    boundRig.ShowOrHideTouchControls(false, true);
                }
                else
                {
                    bool skipAnim = force || rigJustBound;
                    boundRig.ShowOrHideTouchControls(true, skipAnim);
                }

                lastHudVisible = shouldShow;
            }

            if (fightModeChanged || (visibilityChanged && shouldShow))
            {
                ApplyFightMode(inFightMode, shouldShow, skipResetIfUnchanged: !fightModeChanged);
                lastFightMode = inFightMode;
            }

            rigJustBound = false;
        }

        private bool ShouldHideHUD()
        {
            PauseMenuManager pauseMenu = PauseMenuManager.Instance;
            if (pauseMenu != null &&
                (pauseMenu.IsPaused || (pauseMenu.settingsPanel != null && pauseMenu.settingsPanel.activeInHierarchy)))
            {
                return true;
            }

            CutsceneController cutscene = CutsceneController.Instance;
            if (cutscene != null && cutscene.IsPlaying)
            {
                return true;
            }

            if (hideDuringDialogue)
            {
                NPCInteractionSystem npcSystem = NPCInteractionSystem.Instance;
                if (npcSystem != null && npcSystem.IsDialogueOpenOrAnimating)
                {
                    return true;
                }

                InkStoryManager inkManager = InkStoryManager.Instance;
                if (inkManager != null && inkManager.IsDialogueActive)
                {
                    return true;
                }
            }

            if (hideDuringMonologue)
            {
                MonologueSystem monologue = MonologueSystem.Instance;
                if (monologue != null && monologue.IsInMonologue)
                {
                    return true;
                }
            }

            if (hideDuringLoading)
            {
                LoadingManager loading = LoadingManager.Instance;
                if (loading != null && loading.loadingCanvas != null && loading.loadingCanvas.activeInHierarchy)
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyFightMode(bool inFight, bool hudVisible, bool skipResetIfUnchanged)
        {
            if (boundRig == null) return;

            if (hasDualButtons)
            {
                ApplyDualButtonMode(inFight, hudVisible, skipResetIfUnchanged);
            }
            else if (actionButton != null)
            {
                ApplySingleButtonMode(inFight, skipResetIfUnchanged);
            }
        }

        private void ApplyDualButtonMode(bool inFight, bool hudVisible, bool skipResetIfUnchanged)
        {
            TouchButton outgoing = inFight ? actionButton : attackButton;
            TouchButton incoming = inFight ? attackButton : actionButton;

            if (!skipResetIfUnchanged)
            {
                boundRig.ResetState();
                if (outgoing != null)
                {
                    outgoing.ReleaseAllTouches();
                    outgoing.ResetControl();
                }
            }

            if (actionButton != null && actionButton.gameObject.activeSelf != !inFight)
            {
                actionButton.gameObject.SetActive(!inFight);
            }

            if (attackButton != null && attackButton.gameObject.activeSelf != inFight)
            {
                attackButton.gameObject.SetActive(inFight);
            }

            if (hudVisible && incoming != null)
            {
                incoming.ShowControl(true);
            }
        }

        private void ApplySingleButtonMode(bool inFight, bool skipResetIfUnchanged)
        {
            if (!skipResetIfUnchanged)
            {
                boundRig.ResetState();
                actionButton.ReleaseAllTouches();
                actionButton.ResetControl();
            }

            DigitalBinding binding = actionButton.pressBinding;
            if (binding == null)
            {
                binding = new DigitalBinding();
                actionButton.pressBinding = binding;
            }

            binding.Enable();
            binding.ClearAxes();
            binding.ClearKeys();
            binding.AddKey(inFight ? attackKeyBinding : actionKeyBinding);

            Sprite targetSprite = inFight
                ? fallbackAttackSprite
                : (fallbackActionSprite != null ? fallbackActionSprite : capturedInitialActionSprite);

            if (targetSprite != null)
            {
                ApplySpriteToButton(actionButton, targetSprite);
            }
        }

        private static void ApplySpriteToButton(TouchButton button, Sprite sprite)
        {
            TouchButtonSpriteAnimator[] animators = button.GetComponentsInChildren<TouchButtonSpriteAnimator>(true);
            bool updatedAnyAnimator = false;

            for (int i = 0; i < animators.Length; i++)
            {
                TouchButtonSpriteAnimator animator = animators[i];
                if (animator == null) continue;

                animator.SetSprite(sprite);

                Image animImage = animator.GetComponent<Image>();
                if (animImage != null)
                {
                    animImage.sprite = sprite;
                }

                if (animator.sourceControl != null)
                {
                    animator.UpdateAnimator(true);
                }

                updatedAnyAnimator = true;
            }

            if (!updatedAnyAnimator)
            {
                Image fallbackImage = button.GetComponentInChildren<Image>(true);
                if (fallbackImage != null)
                {
                    fallbackImage.sprite = sprite;
                }
            }
        }

        /// <summary>
        /// Forces an immediate re-evaluation of visibility and fight-mode button state.
        /// </summary>
        public void ForceRefresh()
        {
            if (CF2Input.activeRig != boundRig)
            {
                BindRig(CF2Input.activeRig);
            }

            EvaluateAndApplyState(force: true);
        }
    }
}
