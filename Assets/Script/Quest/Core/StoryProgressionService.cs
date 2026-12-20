using System;
using System.Collections.Generic;
using System.Linq;
using MenakSopal.Cutscenes;
using UnityEngine;

/// <summary>
/// Centralized Story Progression & Normal-Play Checkpoint Engine.
/// Restores exact cumulative game state for any point in the story:
/// - Active story/dialogue/cutscene flags (excluding transient/expired flags)
/// - Completed & Active quests + sub-objectives
/// - Used non-repeatable dialogue entries per NPC (so NPCs don't replay Chapter 1 lines)
/// - Scene GameObjects (MaterialsDam, BuiltDam, BrokenDam, Gajah, GajahHead, Fog, scene triggers)
/// - Camera Confiner (WorldConfiner, HutanConfiner, KrandonConfiner)
/// - NPC Spawns & Schedule Sync
/// - Time of Day & Player Position
/// </summary>
public static class StoryProgressionService
{
    [Serializable]
    public class StoryCheckpoint
    {
        public int index;
        public string id;
        public string title;
        public string chapter;
        public string description;
        public string nextActionHint;

        // Quests
        public string[] completedQuestIDs = Array.Empty<string>();
        public string activeQuestID = "";
        public string[] completedObjectivesInActiveQuest = Array.Empty<string>();

        // Flags
        public string[] activeFlags = Array.Empty<string>();
        public string[] expiredFlags = Array.Empty<string>();

        // Used Non-Repeatable Dialogue Entries (npcName -> indices in dialogueEntries)
        public Dictionary<string, int[]> usedDialogueIndices = new Dictionary<string, int[]>();

        // World / Scene State
        public string playerTeleportTarget = "MCHome";
        public string cameraConfiner = "WorldConfiner";
        public float timeOfDayHour = 8f;
        public bool pauseTime = false;
        public string[] objectsToEnable = Array.Empty<string>();
        public string[] objectsToDisable = Array.Empty<string>();
        public bool enableFog = false;
        public string[] npcsToSpawn = Array.Empty<string>();
        public string[] npcsToDespawn = Array.Empty<string>();
    }

    public enum DialogueEntryReadiness
    {
        WillPlayNext,
        AvailableLaterInQueue,
        ConsumedNonRepeatable,
        LockedMissingFlags,
        LockedWrongTimeOfDay
    }

    public class DialogueEntryDiagnostic
    {
        public int index;
        public DialogueEntry entry;
        public DialogueEntryReadiness readiness;
        public List<string> missingFlags = new List<string>();
        public bool isUsed;
        public bool timeMatches;
    }

    private static List<StoryCheckpoint> _checkpoints;

    public static IReadOnlyList<StoryCheckpoint> GetCheckpoints()
    {
        if (_checkpoints == null)
        {
            _checkpoints = BuildCheckpoints();
        }
        return _checkpoints;
    }

    public static StoryCheckpoint GetCheckpointByID(string id)
    {
        return GetCheckpoints().FirstOrDefault(c => string.Equals(c.id, id, StringComparison.OrdinalIgnoreCase));
    }

    public static StoryCheckpoint GetCheckpointByIndex(int index)
    {
        return GetCheckpoints().FirstOrDefault(c => c.index == index);
    }

    /// <summary>
    /// Finds the best matching Normal-Play Checkpoint for a given Quest ID.
    /// </summary>
    public static StoryCheckpoint GetCheckpointForQuest(string questID)
    {
        if (string.IsNullOrEmpty(questID)) return null;

        var checkpoints = GetCheckpoints();

        // First look for a checkpoint where this quest is the primary activeQuestID
        var exact = checkpoints.FirstOrDefault(c => string.Equals(c.activeQuestID, questID, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;

        // Otherwise map legacy/alternative quest IDs to their corresponding checkpoint
        switch (questID)
        {
            case "water_crisis_discovery":
                return GetCheckpointByIndex(2);
            case "seek_guru_guidance":
                return GetCheckpointByIndex(3);
            case "gather_construction_helpers":
                return GetCheckpointByIndex(4);
            case "dam_construction_1":
            case "dam_construction_project":
                return GetCheckpointByIndex(6);
            case "spiritual_investigation":
            case "investigate_dam_destruction":
            case "spiritual_vision_encounter":
                return GetCheckpointByIndex(8);
            case "seek_white_elephant":
            case "find_white_elephant":
                return GetCheckpointByIndex(9);
            case "journey_to_krandon":
                return GetCheckpointByIndex(10);
            case "negotiate_with_mbok_randa":
            case "negotiate_elephant_loan":
                return GetCheckpointByIndex(12);
            case "complete_spirit_sacrifice":
                return GetCheckpointByIndex(13);
            case "witness_dam_success":
                return GetCheckpointByIndex(14);
            case "face_mbok_randa":
            case "face_mbok_randa_anger":
                return GetCheckpointByIndex(15);
            case "escape_krandon_pursuit":
            case "river_spirit_rescue":
                return GetCheckpointByIndex(16);
            case "return_to_padepokan":
            case "complete_truth_telling":
            case "land_naming_ceremony":
            case "story_completion":
                return GetCheckpointByIndex(17);
            case "village_rice_harvest":
                return GetCheckpointByIndex(3);
            default:
                return null;
        }
    }

    /// <summary>
    /// Applies a complete Normal-Play Story Checkpoint in Play Mode.
    /// Suppresses cascading cutscene triggers while bulk-loading state, then syncs world, quests, dialogues, and NPCs.
    /// </summary>
    public static void ApplyCheckpoint(StoryCheckpoint checkpoint, bool teleportPlayer = true)
    {
        if (checkpoint == null)
        {
            Debug.LogWarning("[StoryProgressionService] Cannot apply null checkpoint.");
            return;
        }

        if (!Application.isPlaying)
        {
            Debug.LogWarning("[StoryProgressionService] ApplyCheckpoint requires Play Mode.");
            return;
        }

        var interactionSystem = NPCInteractionSystem.Instance != null
            ? NPCInteractionSystem.Instance
            : UnityEngine.Object.FindFirstObjectByType<NPCInteractionSystem>();

        var questManager = QuestManager.Instance != null
            ? QuestManager.Instance
            : UnityEngine.Object.FindFirstObjectByType<QuestManager>();

        var cutsceneController = CutsceneController.Instance != null
            ? CutsceneController.Instance
            : UnityEngine.Object.FindFirstObjectByType<CutsceneController>();

        var dayNightCycle = DayNightCycle.Instance != null
            ? DayNightCycle.Instance
            : UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();

        var npcManager = NPCManager.Instance != null
            ? NPCManager.Instance
            : UnityEngine.Object.FindFirstObjectByType<NPCManager>();

        var gameSystemsManager = GameSystemsManager.Instance != null
            ? GameSystemsManager.Instance
            : UnityEngine.Object.FindFirstObjectByType<GameSystemsManager>();

        var movePlayer = MovePlayerTo.Instance != null
            ? MovePlayerTo.Instance
            : UnityEngine.Object.FindFirstObjectByType<MovePlayerTo>();

        Debug.Log($"[StoryProgressionService] === Applying Checkpoint #{checkpoint.index:00}: {checkpoint.title} ===");

        // 1. Stop any active dialogue or cutscene and suppress auto-triggering cutscenes during flag sync
        if (cutsceneController != null)
        {
            cutsceneController.SuppressAutoTrigger = true;
            cutsceneController.StopAllAndClearQueue();
        }

        if (interactionSystem != null && interactionSystem.IsInDialogue())
        {
            interactionSystem.EndDialogue();
        }

        try
        {
            // 2. Apply exact active flags silently (ensuring expired flags are excluded)
            if (interactionSystem != null)
            {
                HashSet<string> finalFlags = new HashSet<string>(checkpoint.activeFlags ?? Array.Empty<string>());
                if (checkpoint.expiredFlags != null)
                {
                    foreach (string expired in checkpoint.expiredFlags)
                    {
                        finalFlags.Remove(expired);
                    }
                }

                interactionSystem.SetGameFlagsSilently(finalFlags);
            }

            // 3. Apply Used Non-Repeatable Dialogue Entries so NPCs don't repeat earlier chapters
            if (interactionSystem != null)
            {
                interactionSystem.ResetAllUsedDialogueEntries();
                if (checkpoint.usedDialogueIndices != null)
                {
                    foreach (var kvp in checkpoint.usedDialogueIndices)
                    {
                        interactionSystem.SetUsedDialogueEntries(kvp.Key, kvp.Value);
                    }
                }
            }

            // 4. Sync Quests (Reset all -> Mark prior quests Completed -> Mark active quest & completed sub-objectives)
            if (questManager != null)
            {
                questManager.ResetAllQuests();

                if (checkpoint.completedQuestIDs != null)
                {
                    foreach (string completedId in checkpoint.completedQuestIDs)
                    {
                        questManager.ForceSetQuestStateSilently(completedId, QuestStatus.Completed);
                    }
                }

                if (!string.IsNullOrEmpty(checkpoint.activeQuestID))
                {
                    questManager.ForceSetQuestStateSilently(
                        checkpoint.activeQuestID,
                        QuestStatus.Active,
                        checkpoint.completedObjectivesInActiveQuest);
                }
            }

            // 5. Sync Time of Day
            if (dayNightCycle != null)
            {
                dayNightCycle.SetTime(checkpoint.timeOfDayHour);
                if (checkpoint.pauseTime)
                    dayNightCycle.PauseTime();
                else
                    dayNightCycle.ResumeTime();
            }

            // 6. Sync World GameObjects (Dam states, Elephant props, Fog, manual triggers)
            ApplyWorldObjectStates(checkpoint, cutsceneController);

            // 7. Sync Camera Confiner
            if (gameSystemsManager != null && !string.IsNullOrEmpty(checkpoint.cameraConfiner))
            {
                gameSystemsManager.SetCameraConfinerByName(checkpoint.cameraConfiner);
            }

            // 8. Sync Player Position (if requested)
            if (teleportPlayer && movePlayer != null && !string.IsNullOrEmpty(checkpoint.playerTeleportTarget))
            {
                TeleportPlayerImmediate(movePlayer, checkpoint.playerTeleportTarget);
                if (gameSystemsManager != null && !string.IsNullOrEmpty(checkpoint.cameraConfiner))
                {
                    // Re-snap camera confiner after player position updates
                    gameSystemsManager.SetCameraConfinerByName(checkpoint.cameraConfiner);
                }
            }

            // 9. Sync NPC Schedules & Explicit Spawns/Despawns
            if (npcManager != null)
            {
                npcManager.RespawnAllNPCsForCurrentState();

                if (checkpoint.npcsToDespawn != null)
                {
                    foreach (string npcId in checkpoint.npcsToDespawn)
                    {
                        if (!string.IsNullOrEmpty(npcId))
                            npcManager.DespawnNPC(npcId);
                    }
                }

                if (checkpoint.npcsToSpawn != null)
                {
                    foreach (string npcId in checkpoint.npcsToSpawn)
                    {
                        if (!string.IsNullOrEmpty(npcId))
                        {
                            npcManager.DespawnNPC(npcId);
                            npcManager.SpawnNPCAtCurrentScheduledLocation(npcId);
                        }
                    }
                }
            }
        }
        finally
        {
            if (cutsceneController != null)
            {
                cutsceneController.SuppressAutoTrigger = false;
            }
        }

        Debug.Log($"[StoryProgressionService] Checkpoint #{checkpoint.index:00} applied. Next: {checkpoint.nextActionHint}");
    }

    /// <summary>
    /// Jumps to a specific quest with full normal-play prerequisite state.
    /// Optionally marks objectives up to a specific objective index as completed.
    /// </summary>
    public static void JumpToQuest(string questID, int completedObjectiveCount = 0, bool teleportPlayer = true)
    {
        var checkpoint = GetCheckpointForQuest(questID);
        if (checkpoint != null)
        {
            ApplyCheckpoint(checkpoint, teleportPlayer);
        }

        var questManager = QuestManager.Instance != null
            ? QuestManager.Instance
            : UnityEngine.Object.FindFirstObjectByType<QuestManager>();
        var interactionSystem = NPCInteractionSystem.Instance != null
            ? NPCInteractionSystem.Instance
            : UnityEngine.Object.FindFirstObjectByType<NPCInteractionSystem>();
        var cutsceneController = CutsceneController.Instance != null
            ? CutsceneController.Instance
            : UnityEngine.Object.FindFirstObjectByType<CutsceneController>();

        if (questManager == null) return;

        QuestData quest = questManager.GetQuestByID(questID);
        if (quest == null) return;

        if (cutsceneController != null)
            cutsceneController.SuppressAutoTrigger = true;

        try
        {
            // Ensure requiredFlags and flagsOnStart for this quest are present
            if (interactionSystem != null)
            {
                List<string> flags = interactionSystem.GetGameFlags();
                if (quest.requiredFlags != null)
                {
                    foreach (string req in quest.requiredFlags)
                    {
                        if (!string.IsNullOrEmpty(req) && !flags.Contains(req))
                            flags.Add(req);
                    }
                }
                if (quest.flagsOnStart != null)
                {
                    foreach (string startFlag in quest.flagsOnStart)
                    {
                        if (!string.IsNullOrEmpty(startFlag) && !flags.Contains(startFlag))
                            flags.Add(startFlag);
                    }
                }

                List<string> completedObjIds = new List<string>();
                if (quest.objectives != null && completedObjectiveCount > 0)
                {
                    for (int i = 0; i < Mathf.Min(completedObjectiveCount, quest.objectives.Count); i++)
                    {
                        var obj = quest.objectives[i];
                        completedObjIds.Add(obj.objectiveID);
                        if (!string.IsNullOrEmpty(obj.flagToSetOnComplete) && !flags.Contains(obj.flagToSetOnComplete))
                        {
                            flags.Add(obj.flagToSetOnComplete);
                        }
                    }
                }

                interactionSystem.SetGameFlagsSilently(flags);
                questManager.ForceSetQuestStateSilently(questID, QuestStatus.Active, completedObjIds);
            }
        }
        finally
        {
            if (cutsceneController != null)
                cutsceneController.SuppressAutoTrigger = false;
        }
    }

    /// <summary>
    /// Diagnoses every DialogueEntry on a DialogueData asset against the live game state.
    /// Shows which entry will play next, which ones are consumed, and which ones are locked.
    /// </summary>
    public static List<DialogueEntryDiagnostic> DiagnoseNPCDialogue(DialogueData dialogueData)
    {
        List<DialogueEntryDiagnostic> results = new List<DialogueEntryDiagnostic>();
        if (dialogueData == null || dialogueData.dialogueEntries == null) return results;

        var interactionSystem = NPCInteractionSystem.Instance != null
            ? NPCInteractionSystem.Instance
            : UnityEngine.Object.FindFirstObjectByType<NPCInteractionSystem>();
        var dayNightCycle = DayNightCycle.Instance != null
            ? DayNightCycle.Instance
            : UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();

        List<string> currentFlags = interactionSystem != null ? interactionSystem.GetGameFlags() : new List<string>();
        HashSet<int> usedEntries = interactionSystem != null
            ? interactionSystem.GetUsedDialogueEntries(dialogueData.npcName)
            : new HashSet<int>();
        TimeOfDay currentTime = dayNightCycle != null ? dayNightCycle.CurrentTimeOfDay : TimeOfDay.Day;

        bool foundFirstPlayable = false;

        for (int i = 0; i < dialogueData.dialogueEntries.Length; i++)
        {
            DialogueEntry entry = dialogueData.dialogueEntries[i];
            var diag = new DialogueEntryDiagnostic
            {
                index = i,
                entry = entry,
                isUsed = !entry.isRepeatable && usedEntries.Contains(i)
            };

            // Check time of day
            diag.timeMatches = entry.availableTimesOfDay == null ||
                               entry.availableTimesOfDay.Length == 0 ||
                               entry.availableTimesOfDay.Contains(currentTime);

            // Check required flags
            if (entry.requiredFlags != null)
            {
                foreach (string req in entry.requiredFlags)
                {
                    if (!string.IsNullOrEmpty(req) && !currentFlags.Contains(req))
                    {
                        diag.missingFlags.Add(req);
                    }
                }
            }

            if (diag.isUsed)
            {
                diag.readiness = DialogueEntryReadiness.ConsumedNonRepeatable;
            }
            else if (diag.missingFlags.Count > 0)
            {
                diag.readiness = DialogueEntryReadiness.LockedMissingFlags;
            }
            else if (!diag.timeMatches)
            {
                diag.readiness = DialogueEntryReadiness.LockedWrongTimeOfDay;
            }
            else
            {
                if (!foundFirstPlayable)
                {
                    diag.readiness = DialogueEntryReadiness.WillPlayNext;
                    foundFirstPlayable = true;
                }
                else
                {
                    diag.readiness = DialogueEntryReadiness.AvailableLaterInQueue;
                }
            }

            results.Add(diag);
        }

        return results;
    }

    /// <summary>
    /// 1-Click Fix to make a specific DialogueEntry index on an NPC the very next line they speak!
    /// - Adds any missing requiredFlags for that entry (silently)
    /// - Marks earlier non-repeatable entries (0 .. targetIndex-1) as used so they don't intercept the conversation
    /// - Marks targetIndex as NOT used
    /// - Sets TimeOfDay if required
    /// </summary>
    public static void MakeDialogueEntryPlayNext(DialogueData dialogueData, int targetEntryIndex)
    {
        if (dialogueData == null || dialogueData.dialogueEntries == null) return;
        if (targetEntryIndex < 0 || targetEntryIndex >= dialogueData.dialogueEntries.Length) return;

        var interactionSystem = NPCInteractionSystem.Instance != null
            ? NPCInteractionSystem.Instance
            : UnityEngine.Object.FindFirstObjectByType<NPCInteractionSystem>();
        var dayNightCycle = DayNightCycle.Instance != null
            ? DayNightCycle.Instance
            : UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
        var cutsceneController = CutsceneController.Instance != null
            ? CutsceneController.Instance
            : UnityEngine.Object.FindFirstObjectByType<CutsceneController>();

        if (interactionSystem == null) return;

        DialogueEntry targetEntry = dialogueData.dialogueEntries[targetEntryIndex];

        if (cutsceneController != null)
            cutsceneController.SuppressAutoTrigger = true;

        try
        {
            // 1. Add missing requiredFlags for targetEntry
            List<string> flags = interactionSystem.GetGameFlags();
            if (targetEntry.requiredFlags != null)
            {
                foreach (string req in targetEntry.requiredFlags)
                {
                    if (!string.IsNullOrEmpty(req) && !flags.Contains(req))
                    {
                        flags.Add(req);
                    }
                }
            }
            interactionSystem.SetGameFlagsSilently(flags);

            // 2. Mark all earlier non-repeatable entries (0 .. targetEntryIndex - 1) as used
            for (int i = 0; i < targetEntryIndex; i++)
            {
                if (!dialogueData.dialogueEntries[i].isRepeatable)
                {
                    interactionSystem.SetDialogueEntryUsed(dialogueData.npcName, i, true);
                }
            }

            // 3. Ensure targetEntryIndex itself is NOT marked used
            interactionSystem.SetDialogueEntryUsed(dialogueData.npcName, targetEntryIndex, false);

            // 4. Match time of day if restricted
            if (dayNightCycle != null &&
                targetEntry.availableTimesOfDay != null &&
                targetEntry.availableTimesOfDay.Length > 0 &&
                !targetEntry.availableTimesOfDay.Contains(dayNightCycle.CurrentTimeOfDay))
            {
                dayNightCycle.SetTimeOfDay(targetEntry.availableTimesOfDay[0]);
            }
        }
        finally
        {
            if (cutsceneController != null)
                cutsceneController.SuppressAutoTrigger = false;
        }

        Debug.Log($"[StoryProgressionService] Configured '{dialogueData.npcName}' so Entry #{targetEntryIndex} will play next.");
    }

    private static void ApplyWorldObjectStates(StoryCheckpoint checkpoint, CutsceneController cutsceneController)
    {
        // Default baseline: disable conditional world props unless enabled by checkpoint
        string[] allConditionalObjects = new[] { "MaterialsDam", "BuiltDam", "BrokenDam", "Gajah", "GajahHead" };
        HashSet<string> enableSet = new HashSet<string>(checkpoint.objectsToEnable ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

        foreach (string objId in allConditionalObjects)
        {
            bool shouldEnable = enableSet.Contains(objId);
            SetObjectActiveInScene(objId, shouldEnable, cutsceneController);
        }

        if (checkpoint.objectsToDisable != null)
        {
            foreach (string disableId in checkpoint.objectsToDisable)
            {
                SetObjectActiveInScene(disableId, false, cutsceneController);
            }
        }

        if (checkpoint.objectsToEnable != null)
        {
            foreach (string enableId in checkpoint.objectsToEnable)
            {
                SetObjectActiveInScene(enableId, true, cutsceneController);
            }
        }

        // Fog SpriteRenderer handling
        GameObject fogLayer = GameObject.FindGameObjectWithTag("Fog");
        if (fogLayer != null)
        {
            SpriteRenderer sr = fogLayer.GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.enabled = checkpoint.enableFog;
        }

        // Destroy one-time scene triggers if their corresponding flags are already set
        if (checkpoint.activeFlags != null)
        {
            if (checkpoint.activeFlags.Contains("kegaduhan"))
            {
                var sumurTrigger = UnityEngine.Object.FindFirstObjectByType<cutsceneTrigger>();
                if (sumurTrigger != null)
                    UnityEngine.Object.Destroy(sumurTrigger);
            }

            if (checkpoint.activeFlags.Contains("mbok_randa_angry"))
            {
                var cegatTrigger = UnityEngine.Object.FindFirstObjectByType<cutsceneTriggerCegat>();
                if (cegatTrigger != null)
                    UnityEngine.Object.Destroy(cegatTrigger);
            }
        }
    }

    private static void SetObjectActiveInScene(string identifier, bool active, CutsceneController cutsceneController)
    {
        if (string.IsNullOrEmpty(identifier)) return;
        if (cutsceneController != null)
        {
            cutsceneController.SetSceneGameObjectActive(identifier, active);
        }
    }

    private static void TeleportPlayerImmediate(MovePlayerTo movePlayer, string destinationName)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        Transform targetTransform = null;

        // Check NPCTarget objects first
        GameObject[] npcTargets = GameObject.FindGameObjectsWithTag("NPCTarget");
        foreach (GameObject t in npcTargets)
        {
            if (t != null && string.Equals(t.name, destinationName, StringComparison.OrdinalIgnoreCase))
            {
                targetTransform = t.transform;
                break;
            }
        }

        // Check House tag (e.g. MCHome)
        if (targetTransform == null)
        {
            GameObject[] houses = GameObject.FindGameObjectsWithTag("House");
            foreach (GameObject h in houses)
            {
                if (h != null && string.Equals(h.name, destinationName, StringComparison.OrdinalIgnoreCase))
                {
                    targetTransform = h.transform;
                    break;
                }
            }
        }

        // Fallback to GameObject.Find
        if (targetTransform == null)
        {
            GameObject found = GameObject.Find(destinationName);
            if (found != null)
                targetTransform = found.transform;
        }

        if (targetTransform != null)
        {
            movePlayer.desiredTarget = destinationName;
            player.transform.position = targetTransform.position;
            movePlayer.resumePlayerMovement();
            Debug.Log($"[StoryProgressionService] Teleported player to '{destinationName}' ({targetTransform.position})");
        }
        else
        {
            Debug.LogWarning($"[StoryProgressionService] Teleport target '{destinationName}' not found in current scene.");
        }
    }

    private static List<StoryCheckpoint> BuildCheckpoints()
    {
        return new List<StoryCheckpoint>
        {
            // 01
            new StoryCheckpoint
            {
                index = 1,
                id = "cp01_game_start",
                title = "01. Game Start — Morning at Padepokan",
                chapter = "Chapter 1: Water Crisis",
                description = "Fresh start after intro cutscene (startCutscene). Player is at Padepokan / MCHome ready to walk to the village well.",
                nextActionHint = "Walk to the village well (Sumur) between 07:00-19:00 to trigger sumurCutscene, or talk to Ki Ageng.",
                completedQuestIDs = Array.Empty<string>(),
                activeQuestID = "water_crisis_discovery",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "water_crisis_discovery_active"
                },
                expiredFlags = Array.Empty<string>(),
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0 } }
                },
                playerTeleportTarget = "triggerSquare",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 8f
            },

            // 02
            new StoryCheckpoint
            {
                index = 2,
                id = "cp02_sumur_crowd",
                title = "02. Sumur Crowd — Witnessing Water Crisis",
                chapter = "Chapter 1: Water Crisis",
                description = "sumurCutscene has finished (`kegaduhan` set). Player is near the well ready to talk to Pak Darmo & Bu Sarti.",
                nextActionHint = "Talk to Pak Darmo at the well to discover the water crisis and complete 'water_crisis_discovery'.",
                completedQuestIDs = Array.Empty<string>(),
                activeQuestID = "water_crisis_discovery",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "water_crisis_discovery_active",
                    "kegaduhan"
                },
                expiredFlags = Array.Empty<string>(),
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0 } }
                },
                playerTeleportTarget = "MCPlaceAfter01",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 8.5f
            },

            // 03
            new StoryCheckpoint
            {
                index = 3,
                id = "cp03_seek_guru_guidance",
                title = "03. Crisis Witnessed — Seek Ki Ageng's Guidance",
                chapter = "Chapter 1: Water Crisis",
                description = "Spoke with Pak Darmo (`water_crisis_discovered`, `committed_to_help`). Quest 'seek_guru_guidance' is active.",
                nextActionHint = "Return to Padepokan and talk to Ki Ageng Sinawang (choose 'Ingin membantu') to start 'gather_construction_helpers'.",
                completedQuestIDs = new[] { "water_crisis_discovery" },
                activeQuestID = "seek_guru_guidance",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "perkenalan",
                    "r_ayu_first",
                    "seek_guru_guidance_active"
                },
                expiredFlags = new[] { "water_crisis_discovery_active" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0 } },
                    { "Pak Darmo", new[] { 0, 1 } }
                },
                playerTeleportTarget = "triggerSquare",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 9f
            },

            // 04
            new StoryCheckpoint
            {
                index = 4,
                id = "cp04_gather_helpers",
                title = "04. Guru Permission Granted — Recruit Students & Villagers",
                chapter = "Chapter 2: Dam Preparation",
                description = "Ki Ageng gave his blessing (`guru_guidance_received`). Player needs to recruit students (Andi) and villagers (Joko/Karto).",
                nextActionHint = "Talk to Andi (choose 'Tentu') and Joko/Karto to recruit helpers, which triggers 'transisiKali' cutscene.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance" },
                activeQuestID = "gather_construction_helpers",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "r_ayu_first",
                    "asked_permission_water_project",
                    "guru_guidance_received"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } }
                },
                playerTeleportTarget = "triggerSquare",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 10f
            },

            // 05
            new StoryCheckpoint
            {
                index = 5,
                id = "cp05_river_collect_materials",
                title = "05. At River — Collect 5 Dam Construction Materials",
                chapter = "Chapter 2: Dam Preparation",
                description = "Helpers recruited (`student_helpers_recruited`, `villager_helpers_recruited`) and `transisiKali` moved everyone to the river.",
                nextActionHint = "Pick up 5 dam materials (`MaterialsDam`) around the river, or jump to Checkpoint 06 to skip collection.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance" },
                activeQuestID = "gather_construction_helpers",
                completedObjectivesInActiveQuest = new[] { "recruit_andi", "recruit_budi", "recruit_candra", "recruit_yf", "recruit_joko", "recruit_wh" },
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "r_ayu_first",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "npc_to_river"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0 } },
                    { "Budi", new[] { 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 1, 2 } },
                    { "Karto", new[] { 0, 1, 2 } },
                    { "Bayu", new[] { 0, 1 } }
                },
                playerTeleportTarget = "TempatMCKali",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 12f,
                objectsToEnable = new[] { "MaterialsDam" },
                npcsToSpawn = new[] { "murid_padepokan_1", "murid_padepokan_2", "murid_padepokan_3", "young_farmer", "pemandu_jalan", "warga_haus_3" }
            },

            // 06
            new StoryCheckpoint
            {
                index = 6,
                id = "cp06_materials_collected_talk_budi",
                title = "06. Materials Collected — Talk to Budi to Build First Dam",
                chapter = "Chapter 3: First Dam & Failure",
                description = "All 5 materials collected (`materials_collected` set, `dam_construction_project` active). NPCs are at the river waiting.",
                nextActionHint = "Talk to Budi at the river to add 'dam_dialog_built' and trigger the 'afterDamBuilt' cutscene!",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers" },
                activeQuestID = "dam_construction_project",
                completedObjectivesInActiveQuest = new[] { "collect_materials" },
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "r_ayu_first",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "npc_to_river", "materials_collected_del" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1 } },
                    { "Budi", new[] { 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 1, 2, 3 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } }
                },
                playerTeleportTarget = "TempatMCKali",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 14f,
                objectsToDisable = new[] { "MaterialsDam" },
                npcsToSpawn = new[] { "murid_padepokan_1", "murid_padepokan_2", "murid_padepokan_3", "young_farmer", "warga_haus_3" }
            },

            // 07
            new StoryCheckpoint
            {
                index = 7,
                id = "cp07_first_dam_broken",
                title = "07. First Dam Destroyed — Examine Broken Dam at River",
                chapter = "Chapter 3: First Dam & Failure",
                description = "`afterDamBuilt` cutscene finished: dam was built and destroyed overnight (`dam_broken`, `BrokenDam` active).",
                nextActionHint = "Go to the river / BrokenDam to complete 'witness_failure', then talk to Budi at the river.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers" },
                activeQuestID = "dam_construction_project",
                completedObjectivesInActiveQuest = new[] { "collect_materials", "build_dam_structure" },
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "r_ayu_first",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "npc_to_river", "materials_collected_del" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 1, 2, 3 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } }
                },
                playerTeleportTarget = "TempatMCKali",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 7.5f,
                objectsToEnable = new[] { "BrokenDam" },
                objectsToDisable = new[] { "BuiltDam", "MaterialsDam" }
            },

            // 08
            new StoryCheckpoint
            {
                index = 8,
                id = "cp08_night_vigil_white_crocodile",
                title = "08. Night Vigil — Encounter Buaya Putih at River",
                chapter = "Chapter 4: White Crocodile & Spiritual Pact",
                description = "Spiritual plane combat completed (`kemunculanBuaya` finished). Player is at `BantaranKali` at night facing `buaya_putih`.",
                nextActionHint = "Talk to Buaya Putih (choose 'Menak Sopal' then 'Menerima') to accept the white elephant demand and trigger 'prepKrandon'.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project" },
                activeQuestID = "spiritual_vision_encounter",
                completedObjectivesInActiveQuest = new[] { "perform_ritual", "defeat_monster" },
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "r_ayu_first",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "npc_to_river", "materials_collected_del", "fog_active", "can_attack" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 1, 2, 3 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } }
                },
                playerTeleportTarget = "BantaranKali",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 23f,
                pauseTime = true,
                objectsToEnable = new[] { "BrokenDam" },
                npcsToSpawn = new[] { "buaya_putih" }
            },

            // 09
            new StoryCheckpoint
            {
                index = 9,
                id = "cp09_seek_white_elephant",
                title = "09. Post-Crocodile Pact — Talk to Joko to Depart for Krandon",
                chapter = "Chapter 4: White Crocodile & Spiritual Pact",
                description = "`prepKrandon` cutscene finished (`tribute_demand_received`, `spiritual_interference_confirmed`). Player is at Padepokan near Joko.",
                nextActionHint = "Talk to Joko (`pemandu_jalan`) to learn about Mbok Randa Krandon and start 'journey_to_krandon' (`ForestSequence`).",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter" },
                activeQuestID = "find_white_elephant",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "r_ayu_dam",
                    "searching_for_elephant",
                    "keberadaan_gajah_putih",
                    "keberadaan_gajah"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "npc_to_river", "materials_collected_del", "fog_active", "can_attack" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 1, 2, 3 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } }
                },
                playerTeleportTarget = "mc_prep_krandon",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 9f,
                objectsToEnable = new[] { "BrokenDam" },
                npcsToDespawn = new[] { "buaya_putih" },
                npcsToSpawn = new[] { "pemandu_jalan" }
            },

            // 10
            new StoryCheckpoint
            {
                index = 10,
                id = "cp10_forest_sequence",
                title = "10. Journey to Krandon — Navigating the Forest",
                chapter = "Chapter 5: Krandon & White Elephant",
                description = "`ForestSequence` cutscene placed player in the forest (`mc_in_forest`, `HutanConfiner`, `can_attack` active).",
                nextActionHint = "Navigate through the forest to Krandon entrance, or jump to Checkpoint 11 to arrive at Desa Krandon.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant" },
                activeQuestID = "journey_to_krandon",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "r_ayu_dam",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "journeying_to_krandon",
                    "in_forest",
                    "can_attack"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "npc_to_river", "materials_collected_del", "fog_active", "keberadaan_gajah_putih" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } }
                },
                playerTeleportTarget = "mc_in_forest",
                cameraConfiner = "HutanConfiner",
                timeOfDayHour = 10f,
                objectsToEnable = new[] { "BrokenDam" }
            },

            // 11
            new StoryCheckpoint
            {
                index = 11,
                id = "cp11_arrived_krandon",
                title = "11. Arrived at Desa Krandon — Talk to Joko Outside (06_NegotiateElephant)",
                chapter = "Chapter 5: Krandon & White Elephant",
                description = "Exited forest (`finish_forest`, `arrived_desa_krandon`, `KrandonConfiner`). White elephant (`Gajah`) is visible.",
                nextActionHint = "Talk to Joko in Krandon (adds 'mbr_terrace' and triggers 'ArriveKrandon' cutscene to enter Mbok Randa's house).",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon" },
                activeQuestID = "negotiate_elephant_loan",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "negotiating_for_elephant"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } }
                },
                playerTeleportTarget = "mc_in_krandon",
                cameraConfiner = "KrandonConfiner",
                timeOfDayHour = 11f,
                objectsToEnable = new[] { "BrokenDam", "Gajah" },
                npcsToSpawn = new[] { "pemandu_jalan" }
            },

            // 12
            new StoryCheckpoint
            {
                index = 12,
                id = "cp12_negotiate_mbok_randa",
                title = "12. Inside Mbok Randa's House — Negotiate for White Elephant (06_NegotiateElephant)",
                chapter = "Chapter 5: Krandon & White Elephant",
                description = "`ArriveKrandon` cutscene placed player inside Mbok Randa's house (`mc_in_mbrhouse`, `joko_in_mbr`).",
                nextActionHint = "Talk to Mbok Randa Krandon (choose 'Menjelaskan' -> 'Meminjam Gajah' -> 'Berbohong') to borrow the white elephant, set 'white_elephant_borrowed', and complete '06_NegotiateElephant'.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon" },
                activeQuestID = "negotiate_elephant_loan",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "negotiating_for_elephant",
                    "mbr_terrace",
                    "joko_in_mbr"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3, 4, 5 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } }
                },
                playerTeleportTarget = "mc_in_mbrhouse",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 12f,
                objectsToEnable = new[] { "BrokenDam", "Gajah" },
                npcsToSpawn = new[] { "mbok_randa", "pemandu_jalan" }
            },

            // 13
            new StoryCheckpoint
            {
                index = 13,
                id = "cp13_complete_spirit_sacrifice",
                title = "13. White Elephant Borrowed — Perform River Sacrifice (07_CompleteSacrifice)",
                chapter = "Chapter 5: Krandon & White Elephant",
                description = "White elephant successfully borrowed ('white_elephant_borrowed' set). Player returns to the river with Joko and the elephant to fulfill the spirit's sacrifice pact.",
                nextActionHint = "Talk to Joko ('pemandu_jalan') at the river and interact with GajahRiver to perform the sacrifice (triggers 'ActualSacrificeGajah' cutscene, sets 'spirit_pact_complete', and completes '07_CompleteSacrifice').",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon", "negotiate_elephant_loan" },
                activeQuestID = "complete_spirit_sacrifice",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "mbr_terrace",
                    "done_borrow",
                    "white_elephant_borrowed",
                    "mbok_randa_trusts_player",
                    "deception_used",
                    "returning_with_elephant",
                    "performing_sacrifice_active"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih", "joko_in_mbr", "negotiating_with_mbok_randa" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3, 4, 5 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } },
                    { "Mbok Randa Krandon", new[] { 0, 1, 2, 3 } }
                },
                playerTeleportTarget = "TempatMCAft",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 14f,
                objectsToEnable = new[] { "BrokenDam", "Gajah" },
                objectsToDisable = new[] { "BuiltDam", "GajahHead", "MaterialsDam" },
                npcsToSpawn = new[] {"pemandu_jalan"}
            },

            // 14
            new StoryCheckpoint
            {
                index = 14,
                id = "cp14_witness_dam_success",
                title = "14. Dam Successfully Rebuilt — Witness Water Restored (07_WitnessDamSuccess)",
                chapter = "Chapter 5: Krandon & White Elephant",
                description = "Sacrifice performed ('elephant_sacrifice_complete', 'spirit_pact_complete', 'actual_sacrifice_cutscene_complete'). Dam is built and water flows freely into the fields ('BuiltDam' and 'GajahHead' enabled).",
                nextActionHint = "Talk to Pak Tani ('pak_tani') to celebrate the water return, which sets 'dam_construction_complete', restores village water, and starts '08_FaceMbokRandaAnger'.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon", "negotiate_elephant_loan", "complete_spirit_sacrifice" },
                activeQuestID = "witness_dam_success",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "mbr_terrace",
                    "done_borrow",
                    "white_elephant_borrowed",
                    "mbok_randa_trusts_player",
                    "deception_used",
                    "returning_with_elephant",
                    "final_dam_construction",
                    "elephant_sacrifice_complete",
                    "actual_sacrifice_cutscene_complete",
                    "spirit_pact_complete",
                    "white_elephant_taken",
                    "penjaga_spawn",
                    "witnessing_dam_success_active"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih", "joko_in_mbr", "negotiating_with_mbok_randa", "performing_sacrifice_active" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3, 4, 5, 6, 7 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } },
                    { "Mbok Randa Krandon", new[] { 0, 1, 2, 3, 4 } }
                },
                playerTeleportTarget = "mc_in_field",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 9f,
                objectsToEnable = new[] { "BuiltDam", "GajahHead" },
                objectsToDisable = new[] { "BrokenDam", "Gajah", "MaterialsDam" },
                npcsToSpawn = new[] { "pak_tani", "mbok_randa", "pengawal1", "pengawal2" }
            },

            // 15
            new StoryCheckpoint
            {
                index = 15,
                id = "cp15_face_mbok_randa_anger",
                title = "15. Confrontation with Mbok Randa — Truth Exposed (08_FaceMbokRandaAnger)",
                chapter = "Chapter 6: Confrontation, Chase & Resolution",
                description = "Dam construction complete and water restored ('dam_construction_complete', 'village_water_restored'). Mbok Randa and her guards intercept Menak Sopal at TempatMCFD ('facing_mbok_randa_active', 'mbok_randa_angry').",
                nextActionHint = "Talk to Mbok Randa Krandon (or step into cutsceneTriggerCegat) to trigger 'cegatMC' cutscene, exposing the truth and initiating 'chase_sequence'.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon", "negotiate_elephant_loan", "complete_spirit_sacrifice", "witness_dam_success" },
                activeQuestID = "face_mbok_randa_anger",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "mbr_terrace",
                    "done_borrow",
                    "white_elephant_borrowed",
                    "mbok_randa_trusts_player",
                    "deception_used",
                    "returning_with_elephant",
                    "final_dam_construction",
                    "elephant_sacrifice_complete",
                    "actual_sacrifice_cutscene_complete",
                    "spirit_pact_complete",
                    "white_elephant_taken",
                    "dam_construction_complete",
                    "village_water_restored",
                    "facing_mbok_randa_active",
                    "mbok_randa_angry",
                    "truth_exposed",
                    "menak_menjawab",
                    "menak_minta_maaf",
                    "penjaga_spawn"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih", "joko_in_mbr", "negotiating_with_mbok_randa", "performing_sacrifice_active", "witnessing_dam_success_active" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3, 4, 5, 6, 7 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } },
                    { "Mbok Randa Krandon", new[] { 0, 1, 2, 3, 4, 5, 6 } },
                    { "Pak Tani", new[] { 0, 1, 2, 3, 4, 5, 6 } }
                },
                playerTeleportTarget = "TempatMCFD",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 10f,
                objectsToEnable = new[] { "BuiltDam", "GajahHead" },
                objectsToDisable = new[] { "BrokenDam", "Gajah", "MaterialsDam" },
                npcsToDespawn = new[] { "buaya_putih" },
                npcsToSpawn = new[] { "mbok_randa", "pengawal1", "pengawal2" }
            },

            // 16
            new StoryCheckpoint
            {
                index = 16,
                id = "cp16_after_chase_river_rescue",
                title = "16. After Chase & River Spirit Rescue (afterChase)",
                chapter = "Chapter 6: Confrontation, Chase & Resolution",
                description = "Returned from `RunScene` (`after_chase`, `rescued_by_crocodile`). Ready for `afterChase` cutscene / returning to Padepokan.",
                nextActionHint = "Play `afterChase` cutscene from CutsceneController or jump to Checkpoint 17 for the final truth & naming ceremony.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon", "negotiate_elephant_loan", "complete_spirit_sacrifice", "witness_dam_success", "face_mbok_randa_anger", "river_spirit_rescue" },
                activeQuestID = "return_to_padepokan",
                completedObjectivesInActiveQuest = Array.Empty<string>(),
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "negotiating_for_elephant",
                    "mbr_terrace",
                    "done_borrow",
                    "white_elephant_borrowed",
                    "deception_used",
                    "returning_with_elephant",
                    "final_dam_construction",
                    "elephant_sacrifice_complete",
                    "actual_sacrifice_cutscene_complete",
                    "spirit_pact_complete",
                    "story_complete",
                    "water_crisis_resolved",
                    "hero_of_trenggalek",
                    "facing_mbok_randa_active",
                    "mbok_randa_angry",
                    "menak_menjawab",
                    "menak_minta_maaf",
                    "fleeing_to_river",
                    "reached_river_escape",
                    "river_spirit_rescuing",
                    "drowning_in_river",
                    "rescued_by_crocodile",
                    "spirit_protection_granted",
                    "returning_to_padepokan",
                    "after_chase",
                    "pengawal_answer",
                    "penjaga_spawn"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih", "joko_in_mbr", "chase_sequence" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3, 4, 5, 6, 7 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } },
                    { "Mbok Randa Krandon", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 } },
                    { "Pak Tani", new[] { 0, 1, 2, 3, 4, 5, 6 } }
                },
                playerTeleportTarget = "mc_in_field",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 15f,
                objectsToEnable = new[] { "BuiltDam", "GajahHead" },
                npcsToSpawn = new[] { "mbok_randa", "pengawal1", "pengawal2" }
            },

            // 17
            new StoryCheckpoint
            {
                index = 17,
                id = "cp17_return_padepokan_land_naming",
                title = "17. Finale at Padepokan — Truth Told & Teranging Galih Naming",
                chapter = "Chapter 6: Confrontation, Chase & Resolution",
                description = "Back at Padepokan (`back_to_padepokan`, `mbok_accept`, `reconciliation_complete`). Ki Ageng, Raden Ayu, and Mbok Randa are ready for the finale.",
                nextActionHint = "Talk to Ki Ageng Sinawang or Mbok Randa Krandon to witness the final 'Teranging Galih' declaration.",
                completedQuestIDs = new[] { "water_crisis_discovery", "seek_guru_guidance", "gather_construction_helpers", "dam_construction_project", "spiritual_vision_encounter", "find_white_elephant", "journey_to_krandon", "negotiate_elephant_loan", "complete_spirit_sacrifice", "witness_dam_success", "face_mbok_randa_anger", "river_spirit_rescue", "return_to_padepokan", "complete_truth_telling" },
                activeQuestID = "land_naming_ceremony",
                completedObjectivesInActiveQuest = new[] { "attend_ceremony" },
                activeFlags = new[]
                {
                    "game_started",
                    "story_started",
                    "first_contact",
                    "kegaduhan",
                    "water_crisis_discovered",
                    "river_asked",
                    "committed_to_help",
                    "asked_permission_water_project",
                    "guru_guidance_received",
                    "student_helpers_recruited",
                    "villager_helpers_recruited",
                    "construction_team_ready",
                    "to_river",
                    "materials_collected",
                    "building_first_dam",
                    "dam_dialog_built",
                    "andi_comment_after_dam",
                    "dam_broken",
                    "first_dam_failed",
                    "spiritual_mystery_begins",
                    "investigating_spiritual_cause",
                    "done_examine",
                    "spiritual_vision_active",
                    "accepted_spirit_demand",
                    "white_crocodile_met",
                    "tribute_demand_received",
                    "spiritual_interference_confirmed",
                    "searching_for_elephant",
                    "keberadaan_gajah",
                    "finish_forest",
                    "arrived_desa_krandon",
                    "krandon_unlocked",
                    "negotiating_for_elephant",
                    "mbr_terrace",
                    "done_borrow",
                    "white_elephant_borrowed",
                    "deception_used",
                    "returning_with_elephant",
                    "final_dam_construction",
                    "elephant_sacrifice_complete",
                    "actual_sacrifice_cutscene_complete",
                    "spirit_pact_complete",
                    "story_complete",
                    "water_crisis_resolved",
                    "hero_of_trenggalek",
                    "facing_mbok_randa_active",
                    "mbok_randa_angry",
                    "menak_menjawab",
                    "menak_minta_maaf",
                    "fleeing_to_river",
                    "reached_river_escape",
                    "river_spirit_rescuing",
                    "drowning_in_river",
                    "rescued_by_crocodile",
                    "spirit_protection_granted",
                    "returning_to_padepokan",
                    "after_chase",
                    "pengawal_answer",
                    "back_to_padepokan",
                    "returned_home_safely",
                    "story_events_reported",
                    "confronted_at_padepokan",
                    "telling_truth_active",
                    "complete_story_told",
                    "remorse_expressed",
                    "mbok_accept",
                    "reconciliation_complete",
                    "naming_land_active",
                    "penjaga_spawn"
                },
                expiredFlags = new[] { "water_crisis_discovery_active", "seek_guru_guidance_active", "perkenalan", "r_ayu_first", "r_ayu_dam", "npc_to_river", "materials_collected_del", "fog_active", "can_attack", "journeying_to_krandon", "keberadaan_gajah_putih", "joko_in_mbr", "chase_sequence" },
                usedDialogueIndices = new Dictionary<string, int[]>
                {
                    { "Ki Ageng Sinawang", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 } },
                    { "Raden Ayu Saraswati", new[] { 0, 1, 2, 3, 4, 5 } },
                    { "Pak Darmo", new[] { 0, 1 } },
                    { "Andi", new[] { 0, 1, 2 } },
                    { "Budi", new[] { 0, 1, 2 } },
                    { "Candra", new[] { 0 } },
                    { "Joko", new[] { 0, 1, 2, 3, 4, 5, 6, 7 } },
                    { "Karto", new[] { 0, 1, 2, 3 } },
                    { "Bayu", new[] { 0, 1, 2 } },
                    { "Buaya Putih", new[] { 0, 1 } },
                    { "Mbok Randa Krandon", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 } },
                    { "Pengawal", new[] { 0, 1, 2 } },
                    { "Pak Tani", new[] { 0, 1, 2, 3, 4, 5, 6 } }
                },
                playerTeleportTarget = "triggerSquare",
                cameraConfiner = "WorldConfiner",
                timeOfDayHour = 10f,
                objectsToEnable = new[] { "BuiltDam" },
                objectsToDisable = new[] { "GajahHead", "BrokenDam", "Gajah" },
                npcsToSpawn = new[] { "mbok_randa", "pengawal1", "pengawal2" }
            }
        };
    }
}

