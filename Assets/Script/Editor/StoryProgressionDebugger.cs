using System;
using System.Collections.Generic;
using System.Linq;
using MenakSopal.Cutscenes;
using UnityEditor;
using UnityEngine;

#if UNITY_EDITOR

/// <summary>
/// Comprehensive Story Progression & Normal-Play State Debugger.
/// Solves the missing-flag, expired-flag, unconsumed-dialogue, and cascading-cutscene issues
/// when jumping to mid/late-game story checkpoints.
/// Access via Tools -> Trenggalek Game -> Story Progression Debugger
/// </summary>
public class StoryProgressionDebugger : EditorWindow
{
    [MenuItem("Tools/Trenggalek Game/Story Progression Debugger")]
    public static void ShowWindow()
    {
        var window = EditorWindow.GetWindow<StoryProgressionDebugger>();
        window.titleContent = new GUIContent("Story Progression Debugger");
        window.minSize = new Vector2(780, 560);
    }

    private enum DebuggerTab
    {
        NormalPlayCheckpoints = 0,
        DialogueReadinessInspector = 1,
        AllDiscoveredFlagsAndCutscenes = 2
    }

    private DebuggerTab currentTab = DebuggerTab.NormalPlayCheckpoints;
    private Vector2 checkpointScroll;
    private Vector2 diagnosticScroll;
    private Vector2 flagsScroll;

    // Tab 1: Checkpoints state
    private string selectedChapterFilter = "All Chapters";
    private string[] chapterNames = new[] { "All Chapters" };
    private bool teleportOnJump = true;
    private Dictionary<string, bool> expandedCheckpoints = new Dictionary<string, bool>();

    // Tab 2: Dialogue Readiness Diagnostic state
    private DialogueData[] allStoryDialogues = Array.Empty<DialogueData>();
    private string[] dialogueDisplayNames = Array.Empty<string>();
    private int selectedDialogueIndex = 0;

    // Tab 3: All discovered flags & cutscenes state
    private string flagSearchText = "";
    private bool showOnlyActiveFlags = false;
    private string newCustomFlag = "";
    private List<string> allDiscoveredFlags = new List<string>();
    private CutsceneData[] allCutscenes = Array.Empty<CutsceneData>();

    // Runtime references
    private NPCInteractionSystem interactionSystem;
    private QuestManager questManager;
    private CutsceneController cutsceneController;
    private DayNightCycle dayNightCycle;

    private double lastRepaintTime;

    private void OnEnable()
    {
        RefreshSystemReferences();
        LoadStoryAssetsAndFlags();
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
    }

    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.EnteredEditMode)
        {
            RefreshSystemReferences();
            Repaint();
        }
    }

    private void OnInspectorUpdate()
    {
        if (Application.isPlaying && EditorApplication.timeSinceStartup - lastRepaintTime > 0.5)
        {
            lastRepaintTime = EditorApplication.timeSinceStartup;
            RefreshSystemReferences();
            Repaint();
        }
    }

    private void OnGUI()
    {
        DrawToolbar();
        EditorGUILayout.Space(4);

        DrawLiveStateSummaryBar();
        EditorGUILayout.Space(6);

        // Tabs
        string[] tabLabels = new[]
        {
            $"1. Normal-Play Checkpoints ({StoryProgressionService.GetCheckpoints().Count} Stages)",
            "2. NPC Dialogue Readiness Inspector",
            "3. Live Flags & Cutscene Control"
        };
        currentTab = (DebuggerTab)GUILayout.Toolbar((int)currentTab, tabLabels, GUILayout.Height(26));
        EditorGUILayout.Space(6);

        switch (currentTab)
        {
            case DebuggerTab.NormalPlayCheckpoints:
                DrawCheckpointsTab();
                break;
            case DebuggerTab.DialogueReadinessInspector:
                DrawDialogueDiagnosticTab();
                break;
            case DebuggerTab.AllDiscoveredFlagsAndCutscenes:
                DrawFlagsAndCutscenesTab();
                break;
        }
    }

    #region Top Toolbar & Live Status Bar

    private void DrawToolbar()
    {
        GUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Story Progression & Normal-Play State Debugger", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();

        if (cutsceneController != null)
        {
            bool suppress = GUILayout.Toggle(
                cutsceneController.SuppressAutoTrigger,
                "Suppress Auto-Cutscenes",
                EditorStyles.toolbarButton);
            if (suppress != cutsceneController.SuppressAutoTrigger)
            {
                cutsceneController.SuppressAutoTrigger = suppress;
            }
        }

        if (GUILayout.Button("Open Quest Debugger", EditorStyles.toolbarButton))
        {
            QuestDebugger.ShowWindow();
        }

        if (GUILayout.Button("Reload Assets", EditorStyles.toolbarButton))
        {
            LoadStoryAssetsAndFlags();
            RefreshSystemReferences();
        }

        GUILayout.EndHorizontal();

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Enter Play Mode to jump to Story Checkpoints, inspect live NPC dialogue readiness, or modify runtime flags.",
                MessageType.Info);
        }
    }

    private void DrawLiveStateSummaryBar()
    {
        if (!Application.isPlaying || interactionSystem == null)
            return;

        GUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.BeginHorizontal();

        var activeFlags = interactionSystem.GetGameFlags();
        string activeQuestText = questManager != null && questManager.ActiveQuests.Count > 0
            ? string.Join(", ", questManager.ActiveQuests.Select(q => $"{q.questTitle} ({q.GetCompletedObjectiveCount()}/{q.GetTotalObjectiveCount()})"))
            : "None";

        string timeText = dayNightCycle != null
            ? $"{Mathf.FloorToInt(dayNightCycle.CurrentTime):00}:{Mathf.FloorToInt((dayNightCycle.CurrentTime % 1f) * 60f):00} ({dayNightCycle.CurrentTimeOfDay})"
            : "N/A";

        GUILayout.Label($"Active Quest: {activeQuestText}", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        GUILayout.Label($"Flags: {activeFlags.Count}  |  Completed Quests: {(questManager != null ? questManager.CompletedQuests.Count : 0)}  |  Time: {timeText}", EditorStyles.miniLabel);

        if (dayNightCycle != null)
        {
            if (GUILayout.Button("Morning (08:00)", EditorStyles.miniButtonLeft, GUILayout.Width(95)))
                dayNightCycle.SetTime(8f);
            if (GUILayout.Button("Day (12:00)", EditorStyles.miniButtonMid, GUILayout.Width(75)))
                dayNightCycle.SetTime(12f);
            if (GUILayout.Button("Night (23:00)", EditorStyles.miniButtonRight, GUILayout.Width(85)))
                dayNightCycle.SetTime(23f);
        }

        GUILayout.EndHorizontal();
        GUILayout.EndVertical();
    }

    #endregion

    #region Tab 1: Normal-Play Checkpoints

    private void DrawCheckpointsTab()
    {
        var checkpoints = StoryProgressionService.GetCheckpoints();

        // Filter & options bar
        GUILayout.BeginHorizontal(EditorStyles.helpBox);
        GUILayout.Label("Chapter:", GUILayout.Width(55));
        int currentChapIdx = Mathf.Max(0, Array.IndexOf(chapterNames, selectedChapterFilter));
        int newChapIdx = EditorGUILayout.Popup(currentChapIdx, chapterNames, GUILayout.Width(260));
        selectedChapterFilter = chapterNames[newChapIdx];

        GUILayout.Space(15);
        teleportOnJump = EditorGUILayout.ToggleLeft("Teleport Player & Update Confiner on Jump", teleportOnJump, GUILayout.Width(270));

        GUILayout.FlexibleSpace();

        if (GUILayout.Button("Expand All", EditorStyles.miniButtonLeft, GUILayout.Width(80)))
        {
            foreach (var cp in checkpoints) expandedCheckpoints[cp.id] = true;
        }
        if (GUILayout.Button("Collapse All", EditorStyles.miniButtonRight, GUILayout.Width(80)))
        {
            foreach (var cp in checkpoints) expandedCheckpoints[cp.id] = false;
        }
        GUILayout.EndHorizontal();

        EditorGUILayout.Space(4);

        checkpointScroll = EditorGUILayout.BeginScrollView(checkpointScroll);

        string lastChapterHeader = "";
        foreach (var cp in checkpoints)
        {
            if (selectedChapterFilter != "All Chapters" && cp.chapter != selectedChapterFilter)
                continue;

            if (cp.chapter != lastChapterHeader)
            {
                lastChapterHeader = cp.chapter;
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(lastChapterHeader, EditorStyles.boldLabel);
            }

            DrawCheckpointCard(cp);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawCheckpointCard(StoryProgressionService.StoryCheckpoint cp)
    {
        bool isExpanded = expandedCheckpoints.TryGetValue(cp.id, out bool exp) && exp;

        // Highlight if this checkpoint's activeQuestID matches the currently active quest
        bool isCurrentQuest = Application.isPlaying &&
                              questManager != null &&
                              !string.IsNullOrEmpty(cp.activeQuestID) &&
                              questManager.IsQuestActive(cp.activeQuestID);

        Color origBg = GUI.backgroundColor;
        if (isCurrentQuest)
        {
            GUI.backgroundColor = new Color(0.65f, 0.92f, 0.7f);
        }

        GUILayout.BeginVertical(EditorStyles.helpBox);
        GUI.backgroundColor = origBg;

        GUILayout.BeginHorizontal();

        // Foldout + Title
        isExpanded = EditorGUILayout.Foldout(isExpanded, cp.title, true, EditorStyles.foldoutHeader);
        expandedCheckpoints[cp.id] = isExpanded;

        GUILayout.FlexibleSpace();

        // Target Quest badge
        if (!string.IsNullOrEmpty(cp.activeQuestID))
        {
            GUILayout.Label($"Quest: {cp.activeQuestID}", EditorStyles.miniLabel, GUILayout.Width(175));
        }

        GUI.enabled = Application.isPlaying;

        Color prevBtnBg = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.35f, 0.85f, 0.45f);
        if (GUILayout.Button("⚡ Jump Here (Full Setup)", GUILayout.Width(165), GUILayout.Height(24)))
        {
            StoryProgressionService.ApplyCheckpoint(cp, teleportOnJump);
        }
        GUI.backgroundColor = prevBtnBg;

        if (GUILayout.Button("Flags & Quests Only", GUILayout.Width(125), GUILayout.Height(24)))
        {
            StoryProgressionService.ApplyCheckpoint(cp, teleportPlayer: false);
        }

        GUI.enabled = true;
        GUILayout.EndHorizontal();

        // Summary description & next step hint
        EditorGUILayout.LabelField(cp.description, EditorStyles.wordWrappedMiniLabel);

        Color prevColor = GUI.color;
        GUI.color = new Color(0.4f, 0.85f, 1f);
        EditorGUILayout.LabelField($"▶ What to test next: {cp.nextActionHint}", EditorStyles.wordWrappedMiniLabel);
        GUI.color = prevColor;

        if (isExpanded)
        {
            EditorGUILayout.Space(4);
            EditorGUI.indentLevel++;

            EditorGUILayout.LabelField($"Teleport Target: {cp.playerTeleportTarget}   |   Confiner: {cp.cameraConfiner}   |   Time: {cp.timeOfDayHour:00.0}:00", EditorStyles.miniLabel);

            if (cp.completedQuestIDs != null && cp.completedQuestIDs.Length > 0)
            {
                EditorGUILayout.LabelField($"Completed Quests ({cp.completedQuestIDs.Length}): {string.Join(", ", cp.completedQuestIDs)}", EditorStyles.wordWrappedMiniLabel);
            }

            if (cp.completedObjectivesInActiveQuest != null && cp.completedObjectivesInActiveQuest.Length > 0)
            {
                EditorGUILayout.LabelField($"Pre-Completed Objectives in '{cp.activeQuestID}': {string.Join(", ", cp.completedObjectivesInActiveQuest)}", EditorStyles.wordWrappedMiniLabel);
            }

            if (cp.activeFlags != null && cp.activeFlags.Length > 0)
            {
                EditorGUILayout.LabelField($"Active Flags ({cp.activeFlags.Length}): {string.Join(", ", cp.activeFlags)}", EditorStyles.wordWrappedMiniLabel);
            }

            if (cp.expiredFlags != null && cp.expiredFlags.Length > 0)
            {
                GUI.color = new Color(1f, 0.65f, 0.4f);
                EditorGUILayout.LabelField($"Removed Transient Flags ({cp.expiredFlags.Length}): {string.Join(", ", cp.expiredFlags)}", EditorStyles.wordWrappedMiniLabel);
                GUI.color = prevColor;
            }

            if (cp.usedDialogueIndices != null && cp.usedDialogueIndices.Count > 0)
            {
                string usedSummary = string.Join(" | ", cp.usedDialogueIndices.Select(kvp => $"{kvp.Key}: [{string.Join(",", kvp.Value)}]"));
                EditorGUILayout.LabelField($"Consumed Non-Repeatable Dialogues: {usedSummary}", EditorStyles.wordWrappedMiniLabel);
            }

            if ((cp.objectsToEnable != null && cp.objectsToEnable.Length > 0) ||
                (cp.npcsToSpawn != null && cp.npcsToSpawn.Length > 0))
            {
                string props = cp.objectsToEnable != null && cp.objectsToEnable.Length > 0
                    ? $"Enable Objects: [{string.Join(", ", cp.objectsToEnable)}]  "
                    : "";
                string npcs = cp.npcsToSpawn != null && cp.npcsToSpawn.Length > 0
                    ? $"Spawn NPCs: [{string.Join(", ", cp.npcsToSpawn)}]"
                    : "";
                EditorGUILayout.LabelField($"{props}{npcs}", EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUI.indentLevel--;
        }

        GUILayout.EndVertical();
    }

    #endregion

    #region Tab 2: NPC Dialogue Readiness Inspector

    private void DrawDialogueDiagnosticTab()
    {
        if (allStoryDialogues == null || allStoryDialogues.Length == 0)
        {
            EditorGUILayout.HelpBox("No DialogueData assets found in Resources/Dialogues/Story.", MessageType.Warning);
            return;
        }

        GUILayout.BeginHorizontal(EditorStyles.helpBox);
        GUILayout.Label("Select NPC Dialogue Asset:", EditorStyles.boldLabel, GUILayout.Width(175));
        selectedDialogueIndex = Mathf.Clamp(selectedDialogueIndex, 0, dialogueDisplayNames.Length - 1);
        selectedDialogueIndex = EditorGUILayout.Popup(selectedDialogueIndex, dialogueDisplayNames, GUILayout.Width(280));

        DialogueData selectedDialogue = allStoryDialogues[selectedDialogueIndex];

        if (GUILayout.Button("Ping Asset", GUILayout.Width(85)))
        {
            EditorGUIUtility.PingObject(selectedDialogue);
            Selection.activeObject = selectedDialogue;
        }

        if (Application.isPlaying && interactionSystem != null)
        {
            if (GUILayout.Button("Reset Used Entries for This NPC", GUILayout.Width(200)))
            {
                interactionSystem.ResetUsedDialogueEntries(selectedDialogue.npcName);
            }
        }

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "NPCInteractionSystem evaluates dialogueEntries from #0 downwards and picks the FIRST entry whose requiredFlags & TimeOfDay match and is not marked 'Used'.\n" +
            "If an NPC plays the wrong line, click '⚡ Make This Play Next' on the desired entry below!",
            MessageType.None);

        diagnosticScroll = EditorGUILayout.BeginScrollView(diagnosticScroll);

        var diagnostics = StoryProgressionService.DiagnoseNPCDialogue(selectedDialogue);

        foreach (var diag in diagnostics)
        {
            DrawDialogueEntryDiagnosticCard(selectedDialogue, diag);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawDialogueEntryDiagnosticCard(DialogueData dialogueData, StoryProgressionService.DialogueEntryDiagnostic diag)
    {
        Color origBg = GUI.backgroundColor;
        string statusBadge;

        switch (diag.readiness)
        {
            case StoryProgressionService.DialogueEntryReadiness.WillPlayNext:
                GUI.backgroundColor = new Color(0.4f, 0.95f, 0.5f);
                statusBadge = "★ WILL PLAY NEXT";
                break;
            case StoryProgressionService.DialogueEntryReadiness.AvailableLaterInQueue:
                GUI.backgroundColor = new Color(0.75f, 0.9f, 1f);
                statusBadge = "AVAILABLE (Blocked by earlier playable entry)";
                break;
            case StoryProgressionService.DialogueEntryReadiness.ConsumedNonRepeatable:
                GUI.backgroundColor = new Color(0.65f, 0.65f, 0.65f);
                statusBadge = "CONSUMED (Non-Repeatable Used)";
                break;
            case StoryProgressionService.DialogueEntryReadiness.LockedMissingFlags:
                GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                statusBadge = $"LOCKED (Missing: {string.Join(", ", diag.missingFlags)})";
                break;
            case StoryProgressionService.DialogueEntryReadiness.LockedWrongTimeOfDay:
                GUI.backgroundColor = new Color(1f, 0.8f, 0.4f);
                statusBadge = "LOCKED (Wrong Time of Day)";
                break;
            default:
                statusBadge = "UNKNOWN";
                break;
        }

        GUILayout.BeginVertical(EditorStyles.helpBox);
        GUI.backgroundColor = origBg;

        GUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Entry #{diag.index}  —  {statusBadge}", EditorStyles.boldLabel);

        GUILayout.FlexibleSpace();

        EditorGUILayout.LabelField(diag.entry.isRepeatable ? "[Repeatable]" : "[One-Shot / Non-Repeatable]", EditorStyles.miniLabel, GUILayout.Width(155));

        if (Application.isPlaying && interactionSystem != null)
        {
            if (!diag.entry.isRepeatable)
            {
                bool newUsed = GUILayout.Toggle(diag.isUsed, "Used", EditorStyles.miniButton, GUILayout.Width(55));
                if (newUsed != diag.isUsed)
                {
                    interactionSystem.SetDialogueEntryUsed(dialogueData.npcName, diag.index, newUsed);
                }
            }

            if (GUILayout.Button("⚡ Make This Play Next", EditorStyles.miniButton, GUILayout.Width(145)))
            {
                StoryProgressionService.MakeDialogueEntryPlayNext(dialogueData, diag.index);
            }
        }
        GUILayout.EndHorizontal();

        // Preview text
        string preview = diag.entry.dialogueText ?? "";
        if (preview.Length > 140) preview = preview.Substring(0, 140) + "...";
        EditorGUILayout.LabelField($"\"{preview}\"", EditorStyles.wordWrappedLabel);

        // Metadata line
        List<string> metaParts = new List<string>();
        if (diag.entry.requiredFlags != null && diag.entry.requiredFlags.Length > 0)
            metaParts.Add($"Requires: [{string.Join(", ", diag.entry.requiredFlags)}]");
        else
            metaParts.Add("Requires: [None / Always Matches!]");

        if (diag.entry.flagsToAdd != null && diag.entry.flagsToAdd.Length > 0)
            metaParts.Add($"Adds: [{string.Join(", ", diag.entry.flagsToAdd)}]");

        if (diag.entry.flagsToRemove != null && diag.entry.flagsToRemove.Length > 0)
            metaParts.Add($"Removes: [{string.Join(", ", diag.entry.flagsToRemove)}]");

        if (diag.entry.hasChoices && diag.entry.choices != null && diag.entry.choices.Length > 0)
        {
            var choiceAdds = diag.entry.choices
                .Where(c => c.flagsToAdd != null && c.flagsToAdd.Length > 0)
                .SelectMany(c => c.flagsToAdd)
                .Distinct()
                .ToArray();
            if (choiceAdds.Length > 0)
                metaParts.Add($"Choice Adds: [{string.Join(", ", choiceAdds)}]");

            var choiceQuests = diag.entry.choices
                .Where(c => !string.IsNullOrEmpty(c.questToStart))
                .Select(c => c.questToStart)
                .Distinct()
                .ToArray();
            if (choiceQuests.Length > 0)
                metaParts.Add($"Choice Starts Quest: [{string.Join(", ", choiceQuests)}]");
        }

        EditorGUILayout.LabelField(string.Join("   |   ", metaParts), EditorStyles.wordWrappedMiniLabel);

        GUILayout.EndVertical();
    }

    #endregion

    #region Tab 3: All Discovered Flags & Cutscenes

    private void DrawFlagsAndCutscenesTab()
    {
        // Cutscene Quick-Play Bar
        if (allCutscenes != null && allCutscenes.Length > 0)
        {
            GUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Cutscenes in Resources/Cutscenes ({allCutscenes.Length})", EditorStyles.boldLabel);

            int perRow = 4;
            for (int i = 0; i < allCutscenes.Length; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(i + perRow, allCutscenes.Length); j++)
                {
                    var cs = allCutscenes[j];
                    GUI.enabled = Application.isPlaying && cutsceneController != null;
                    if (GUILayout.Button($"▶ {cs.cutsceneID}", EditorStyles.miniButton))
                    {
                        cutsceneController.PlayCutscene(cs);
                    }
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        EditorGUILayout.Space(4);

        // Filter & Custom Flag Adder
        GUILayout.BeginHorizontal(EditorStyles.helpBox);
        GUILayout.Label("Search Flag:", GUILayout.Width(75));
        flagSearchText = EditorGUILayout.TextField(flagSearchText, GUILayout.Width(180));
        showOnlyActiveFlags = EditorGUILayout.ToggleLeft("Active Only", showOnlyActiveFlags, GUILayout.Width(90));

        GUILayout.Space(15);
        GUILayout.Label("Add Custom Flag:", GUILayout.Width(105));
        newCustomFlag = EditorGUILayout.TextField(newCustomFlag, GUILayout.Width(150));

        GUI.enabled = Application.isPlaying && interactionSystem != null && !string.IsNullOrWhiteSpace(newCustomFlag);
        if (GUILayout.Button("Add (Fire Events)", EditorStyles.miniButtonLeft, GUILayout.Width(110)))
        {
            interactionSystem.AddGameFlag(newCustomFlag.Trim());
            if (!allDiscoveredFlags.Contains(newCustomFlag.Trim()))
                allDiscoveredFlags.Add(newCustomFlag.Trim());
            newCustomFlag = "";
        }
        if (GUILayout.Button("Add Silently", EditorStyles.miniButtonRight, GUILayout.Width(85)))
        {
            var flags = interactionSystem.GetGameFlags();
            if (!flags.Contains(newCustomFlag.Trim()))
            {
                flags.Add(newCustomFlag.Trim());
                interactionSystem.SetGameFlagsSilently(flags);
            }
            if (!allDiscoveredFlags.Contains(newCustomFlag.Trim()))
                allDiscoveredFlags.Add(newCustomFlag.Trim());
            newCustomFlag = "";
        }
        GUI.enabled = true;

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        flagsScroll = EditorGUILayout.BeginScrollView(flagsScroll);

        List<string> currentFlags = Application.isPlaying && interactionSystem != null
            ? interactionSystem.GetGameFlags()
            : new List<string>();

        var filteredFlags = allDiscoveredFlags.AsEnumerable();
        if (!string.IsNullOrEmpty(flagSearchText))
        {
            filteredFlags = filteredFlags.Where(f => f.IndexOf(flagSearchText, StringComparison.OrdinalIgnoreCase) >= 0);
        }
        if (showOnlyActiveFlags)
        {
            filteredFlags = filteredFlags.Where(f => currentFlags.Contains(f));
        }

        var flagList = filteredFlags.ToList();
        int columns = 2;
        for (int i = 0; i < flagList.Count; i += columns)
        {
            GUILayout.BeginHorizontal();
            for (int c = 0; c < columns && (i + c) < flagList.Count; c++)
            {
                string flag = flagList[i + c];
                bool isActive = currentFlags.Contains(flag);

                GUILayout.BeginHorizontal(EditorStyles.helpBox, GUILayout.Width(position.width * 0.47f));

                GUI.enabled = Application.isPlaying && interactionSystem != null;
                bool newState = EditorGUILayout.Toggle(isActive, GUILayout.Width(18));
                if (newState != isActive && interactionSystem != null)
                {
                    // Silent toggle by default when suppress is on, otherwise normal
                    if (cutsceneController != null && cutsceneController.SuppressAutoTrigger)
                    {
                        var updated = interactionSystem.GetGameFlags();
                        if (newState) updated.Add(flag);
                        else updated.Remove(flag);
                        interactionSystem.SetGameFlagsSilently(updated);
                    }
                    else
                    {
                        if (newState) interactionSystem.AddGameFlag(flag);
                        else interactionSystem.RemoveGameFlag(flag);
                    }
                }
                GUI.enabled = true;

                Color orig = GUI.color;
                GUI.color = isActive ? Color.green : Color.white;
                EditorGUILayout.LabelField(flag, isActive ? EditorStyles.boldLabel : EditorStyles.label);
                GUI.color = orig;

                GUILayout.EndHorizontal();
            }
            GUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
    }

    #endregion

    #region Asset Discovery & Reference Refresh

    private void RefreshSystemReferences()
    {
        if (Application.isPlaying)
        {
            interactionSystem = NPCInteractionSystem.Instance != null
                ? NPCInteractionSystem.Instance
                : FindFirstObjectByType<NPCInteractionSystem>();
            questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : FindFirstObjectByType<QuestManager>();
            cutsceneController = CutsceneController.Instance != null
                ? CutsceneController.Instance
                : FindFirstObjectByType<CutsceneController>();
            dayNightCycle = DayNightCycle.Instance != null
                ? DayNightCycle.Instance
                : FindFirstObjectByType<DayNightCycle>();
        }
        else
        {
            interactionSystem = null;
            questManager = null;
            cutsceneController = null;
            dayNightCycle = null;
        }
    }

    private void LoadStoryAssetsAndFlags()
    {
        // 1. Chapters from StoryProgressionService
        var checkpoints = StoryProgressionService.GetCheckpoints();
        var chapters = new List<string> { "All Chapters" };
        chapters.AddRange(checkpoints.Select(c => c.chapter).Distinct());
        chapterNames = chapters.ToArray();

        // 2. Load all Story DialogueData assets (prefer _ID assets first)
        var loadedDialogues = Resources.LoadAll<DialogueData>("Dialogues/Story");
        if (loadedDialogues == null || loadedDialogues.Length == 0)
            loadedDialogues = Resources.LoadAll<DialogueData>("Dialogues");

        allStoryDialogues = (loadedDialogues ?? Array.Empty<DialogueData>())
            .OrderBy(d => d.name.EndsWith("_EN") ? 1 : 0)
            .ThenBy(d => d.npcName)
            .ToArray();

        dialogueDisplayNames = allStoryDialogues
            .Select(d => $"{d.npcName} ({d.name})")
            .ToArray();

        // 3. Load all Cutscenes
        allCutscenes = (Resources.LoadAll<CutsceneData>("Cutscenes") ?? Array.Empty<CutsceneData>())
            .OrderBy(c => c.cutsceneID)
            .ToArray();

        // 4. Discover all flags from Checkpoints, Quests, Dialogues, and Cutscenes
        HashSet<string> discovered = new HashSet<string>(StringComparer.Ordinal);

        foreach (var cp in checkpoints)
        {
            if (cp.activeFlags != null)
                foreach (var f in cp.activeFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
            if (cp.expiredFlags != null)
                foreach (var f in cp.expiredFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
        }

        var allQuests = Resources.LoadAll<QuestData>("Quests");
        if (allQuests != null)
        {
            foreach (var q in allQuests)
            {
                if (q.requiredFlags != null) foreach (var f in q.requiredFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                if (q.flagsOnStart != null) foreach (var f in q.flagsOnStart) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                if (q.flagsOnComplete != null) foreach (var f in q.flagsOnComplete) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                if (q.objectives != null)
                {
                    foreach (var o in q.objectives)
                    {
                        if (!string.IsNullOrEmpty(o.flagToSetOnComplete)) discovered.Add(o.flagToSetOnComplete);
                        if (o.requiredFlags != null) foreach (var f in o.requiredFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                    }
                }
            }
        }

        foreach (var d in allStoryDialogues)
        {
            if (d.dialogueEntries == null) continue;
            foreach (var e in d.dialogueEntries)
            {
                if (e.requiredFlags != null) foreach (var f in e.requiredFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                if (e.flagsToAdd != null) foreach (var f in e.flagsToAdd) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                if (e.flagsToRemove != null) foreach (var f in e.flagsToRemove) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                if (e.choices != null)
                {
                    foreach (var ch in e.choices)
                    {
                        if (ch.requiredFlags != null) foreach (var f in ch.requiredFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                        if (ch.flagsToAdd != null) foreach (var f in ch.flagsToAdd) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                        if (ch.flagsToRemove != null) foreach (var f in ch.flagsToRemove) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
                    }
                }
            }
        }

        foreach (var cs in allCutscenes)
        {
            if (!string.IsNullOrEmpty(cs.triggerFlag)) discovered.Add(cs.triggerFlag);
            if (cs.requiredFlags != null) foreach (var f in cs.requiredFlags) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
            if (cs.flagsOnStart != null) foreach (var f in cs.flagsOnStart) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
            if (cs.flagsOnComplete != null) foreach (var f in cs.flagsOnComplete) if (!string.IsNullOrEmpty(f)) discovered.Add(f);
        }

        allDiscoveredFlags = discovered.OrderBy(f => f).ToList();
    }

    #endregion
}

#endif
