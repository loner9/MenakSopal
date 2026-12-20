using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Unity.VisualStudio.Editor;
using UnityEngine;

[System.Serializable]
public class ConditionalSchedule
{
    public NPCScheduleData scheduleData;
    public string[] requiredFlags = new string[0];
    public string[] excludeFlags = new string[0];
    public int priority = 0;
    public string description = "Default Schedule";
}

[System.Serializable]
public class NPCSpawnData
{
    [Header("NPC Prefab")]
    public GameObject npcPrefab;
    public string npcID; // Unique identifier for save/load

    [Header("Spawn Settings")]
    public bool spawnAtStart = true;

    [Header("Schedule Data")]
    [Tooltip("NPCScheduleData contains spawn position (home location) and all scheduling info")]
    public NPCScheduleData scheduleData;

    [Header("Conditional Schedules (Optional)")]
    [Tooltip("Alternative schedules based on story flags. If empty, uses scheduleData above.")]
    public ConditionalSchedule[] conditionalSchedules = new ConditionalSchedule[0];

    [Header("Spawn Conditions")]
    public string[] requiredFlags; // For quest-based spawning
}

public class NPCManager : MonoBehaviour
{
    [Header("NPC Management")]
    public List<NPCSpawnData> npcSpawnList = new List<NPCSpawnData>();
    public Transform npcParent; // Optional parent object for organization


    [Header("Performance Settings")]
    [Tooltip("Enable basic performance optimization for large numbers of NPCs")]
    public bool enablePerformanceOptimization = false;

    [Header("Debug")]
    public bool showDebugInfo = false;
    public bool showSpawnAreas = true;

    // Runtime data
    private List<NPC> spawnedNPCs = new List<NPC>();

    // Systems integration
    private DayNightCycle dayNightCycle;
    private NPCInteractionSystem interactionSystem;
    private Transform player;


    // Schedule management
    private int currentHour = -1;
    private Dictionary<NPC, ScheduleCommand> pendingCommands = new Dictionary<NPC, ScheduleCommand>();

    // Events
    public System.Action<NPC> OnNPCSpawned;
    public System.Action<NPC> OnNPCDespawned;
    public System.Action<List<NPC>> OnNPCListUpdated;

    private Animator fadeAnimator;

    public static NPCManager Instance { get; private set; }

    #region Initialization

    private void Awake()
    {
        // Create NPC parent if not assigned
        if (npcParent == null)
        {
            GameObject parentGO = new GameObject("NPCs");
            parentGO.transform.SetParent(transform);
            npcParent = parentGO.transform;
        }

        if (Instance != null && Instance != this)
        {
            Destroy(this);
        }
        else
        {
            Instance = this;
        }
    }

    private void Start()
    {
        // Find required systems
        dayNightCycle = FindObjectOfType<DayNightCycle>();
        interactionSystem = FindObjectOfType<NPCInteractionSystem>();

        // Find player
        GameObject playerGO = GameObject.FindGameObjectWithTag("Player");
        if (playerGO != null)
            player = playerGO.transform;

        // Subscribe to time events
        if (dayNightCycle != null)
        {
            dayNightCycle.OnTimeChanged += OnTimeChanged;
        }

        GameObject ImageFadeGO = GameObject.FindGameObjectWithTag("FadeImage");
        if (ImageFadeGO != null)
        {
            fadeAnimator = ImageFadeGO.GetComponent<Animator>();
        }

        if (LoadingManager.Instance != null) LoadingManager.Instance.RegisterSystemBusy("NPCs");

        // Clear any stale tag cache from a previous scene before spawning
        NPCScheduleData.ClearAllCaches();

        // Spawn initial NPCs
        SpawnInitialNPCs();

        if (LoadingManager.Instance != null) LoadingManager.Instance.ReportSystemReady("NPCs");

        // Set up flag monitoring for schedule updates
        SetupFlagMonitoring();
    }

    private void OnDestroy()
    {
        if (dayNightCycle != null)
        {
            dayNightCycle.OnTimeChanged -= OnTimeChanged;
        }

        FlagMonitorSystem.UnregisterWatchersFor(this);

        CancelInvoke();
    }

    private void SetupFlagMonitoring()
    {
        // Monitor flag changes that might affect NPC schedules
        // We'll watch for any flag additions and update schedules accordingly
        FlagMonitorSystem.WatchFlagAdded("game_started", () =>
        {
            Debug.Log("[NPCManager] game_started flag detected - updating NPC schedules");
            UpdateNPCSchedules();
        });


        FlagMonitorSystem.WatchFlagAdded("story_started", () =>
        {
            Debug.Log("[NPCManager] story_started flag detected - updating NPC schedules");
            UpdateNPCSchedules();
        });

        FlagMonitorSystem.WatchFlagAdded("first_contact", () =>
        {
            if (this == null) return;
            try
            {
                if (fadeAnimator != null)
                {
                    fadeAnimator.Play("fade");
                }

                Invoke("movePlayer", 0.8f);

            }
            catch (Exception e)
            {
                Debug.LogError("[NPCManager] Error while moving player: " + e.Message);
            }
        }, triggerIfExists: false);

        // You can add more specific flag watchers here as needed
        // For now, we'll also do a general update on any major story flags
        FlagMonitorSystem.WatchFlagAdded("water_crisis_discovered", () =>
        {
            Debug.Log("[NPCManager] water_crisis_discovered flag detected - updating NPC schedules");
            UpdateNPCSchedules();
        });
    }

    private void movePlayer()
    {
        if (MovePlayerTo.Instance != null)
        {
            MovePlayerTo.Instance.MovePlayer();
        }
        else
        {
            Debug.LogError("[NPCManager] Cannot move player - MovePlayerTo.Instance is null!");
        }
    }

    #endregion

    #region NPC Spawning

    private void SpawnInitialNPCs()
    {
        Debug.Log($"[NPC MANAGER DEBUG] ===== INITIAL NPC SPAWN PROCESS =====");
        Debug.Log($"[NPC MANAGER DEBUG] Total NPCs in spawn list: {npcSpawnList.Count}");

        int attemptedSpawns = 0;
        int successfulSpawns = 0;

        foreach (var spawnData in npcSpawnList)
        {
            Debug.Log($"[NPC MANAGER DEBUG] Processing {spawnData.npcID}:");
            Debug.Log($"  - spawnAtStart: {spawnData.spawnAtStart}");
            Debug.Log($"  - npcPrefab: {(spawnData.npcPrefab != null ? "ASSIGNED" : "NULL")}");
            Debug.Log($"  - scheduleData: {(spawnData.scheduleData != null ? "ASSIGNED" : "NULL")}");

            if (spawnData.spawnAtStart)
            {
                attemptedSpawns++;
                Debug.Log($"[NPC MANAGER DEBUG] Attempting to spawn {spawnData.npcID}...");

                bool shouldSpawn = ShouldSpawnNPC(spawnData);
                Debug.Log($"[NPC MANAGER DEBUG] Should spawn {spawnData.npcID}: {shouldSpawn}");

                if (shouldSpawn)
                {
                    NPC spawned = null;
                    if (dayNightCycle != null)
                    {
                        NPCScheduleData applicableSchedule = GetApplicableSchedule(spawnData);
                        int hour = Mathf.FloorToInt(dayNightCycle.CurrentTime);
                        if (applicableSchedule != null && hour > applicableSchedule.spawnHour)
                        {
                            spawned = SpawnNPCAtCurrentScheduledLocation(spawnData.npcID);
                        }
                    }

                    if (spawned == null)
                    {
                        spawned = SpawnNPC(spawnData);
                    }

                    if (spawned != null)
                    {
                        successfulSpawns++;
                        Debug.Log($"[NPC MANAGER DEBUG] ✅ Successfully spawned {spawnData.npcID}");
                    }
                    else
                    {
                        Debug.LogError($"[NPC MANAGER DEBUG] ❌ Failed to spawn {spawnData.npcID} - SpawnNPC returned null");
                    }
                }
                else
                {
                    Debug.Log($"[NPC MANAGER DEBUG] ⏭️ Skipping {spawnData.npcID} - spawn conditions not met");
                }
            }
            else
            {
                Debug.Log($"[NPC MANAGER DEBUG] ⏭️ Skipping {spawnData.npcID} - spawnAtStart is false");
            }

            Debug.Log($"[NPC MANAGER DEBUG] --------------------------------");
        }

        Debug.Log($"[NPC MANAGER DEBUG] ===== SPAWN SUMMARY =====");
        Debug.Log($"[NPC MANAGER DEBUG] Total NPCs in list: {npcSpawnList.Count}");
        Debug.Log($"[NPC MANAGER DEBUG] Attempted spawns: {attemptedSpawns}");
        Debug.Log($"[NPC MANAGER DEBUG] Successful spawns: {successfulSpawns}");
        Debug.Log($"[NPC MANAGER DEBUG] Currently spawned NPCs: {spawnedNPCs.Count}");
        Debug.Log($"NPCManager: Spawned {spawnedNPCs.Count} NPCs at start");
    }

    public NPC SpawnNPC(NPCSpawnData spawnData)
    {
        if (spawnData.npcPrefab == null)
        {
            Debug.LogError($"NPCManager: No prefab assigned for NPC spawn data");
            return null;
        }

        // Check if NPC already exists
        if (GetNPCByID(spawnData.npcID) != null)
        {
            Debug.LogWarning($"NPCManager: NPC with ID '{spawnData.npcID}' already exists");
            return null;
        }

        // Get spawn position from applicable schedule data (home position)
        Vector2 spawnPos = Vector2.zero;
        NPCScheduleData applicableSchedule = GetApplicableSchedule(spawnData) ?? spawnData.scheduleData;
        if (applicableSchedule != null)
        {
            spawnPos = applicableSchedule.GetHomePosition();
        }
        else
        {
            Debug.LogError($"NPCManager: No schedule data assigned for NPC '{spawnData.npcID}'");
            return null;
        }

        GameObject npcGO = Instantiate(spawnData.npcPrefab, spawnPos, Quaternion.identity, npcParent);
        NPC npc = npcGO.GetComponent<NPC>();

        if (npc == null)
        {
            Debug.LogError($"NPCManager: Spawned object does not have NPC component!");
            Destroy(npcGO);
            return null;
        }

        // Configure NPC
        SetupNPC(npc, spawnData);

        // Track the NPC
        spawnedNPCs.Add(npc);

        // Notify systems
        OnNPCSpawned?.Invoke(npc);
        OnNPCListUpdated?.Invoke(spawnedNPCs);

        Debug.Log($"NPCManager: Spawned NPC '{npc.npcName}' at {spawnPos}");
        return npc;
    }

    private void SetupNPC(NPC npc, NPCSpawnData spawnData)
    {
        // Set unique ID
        npc.gameObject.name = $"NPC_{spawnData.npcID}";

        // Apply schedule data - check conditional schedules first
        NPCScheduleData scheduleToUse = GetApplicableSchedule(spawnData);

        if (scheduleToUse != null)
        {
            npc.scheduleData = scheduleToUse;
            Debug.Log($"[NPCManager] Applied schedule for {spawnData.npcID}: {scheduleToUse.name}");
        }
        else
        {
            Debug.LogError($"NPCManager: No applicable schedule data for NPC '{spawnData.npcID}'");
        }

        // Force schedule update based on current time
        if (dayNightCycle != null)
        {
            npc.currentTimeOfDay = dayNightCycle.CurrentTimeOfDay;
        }
    }

    private NPCScheduleData GetApplicableSchedule(NPCSpawnData spawnData)
    {
        // Get current game flags
        List<string> gameFlags = GetGameFlags();

        // Check conditional schedules first (higher priority)
        if (spawnData.conditionalSchedules != null && spawnData.conditionalSchedules.Length > 0)
        {
            // Sort by priority (highest first)
            var sortedSchedules = spawnData.conditionalSchedules
                .Where(cs => cs != null && cs.scheduleData != null)
                .OrderByDescending(cs => cs.priority)
                .ToArray();

            foreach (var conditionalSchedule in sortedSchedules)
            {
                bool meetsRequirements = true;

                // Check required flags
                if (conditionalSchedule.requiredFlags != null && conditionalSchedule.requiredFlags.Length > 0)
                {
                    foreach (string requiredFlag in conditionalSchedule.requiredFlags)
                    {
                        if (!gameFlags.Contains(requiredFlag))
                        {
                            meetsRequirements = false;
                            Debug.Log($"[NPCManager] Conditional schedule '{conditionalSchedule.description}' for {spawnData.npcID}: missing required flag '{requiredFlag}'");
                            break;
                        }
                    }
                }

                // Check exclude flags (if any of these exist, don't use this schedule)
                if (meetsRequirements && conditionalSchedule.excludeFlags != null && conditionalSchedule.excludeFlags.Length > 0)
                {
                    foreach (string excludeFlag in conditionalSchedule.excludeFlags)
                    {
                        if (gameFlags.Contains(excludeFlag))
                        {
                            meetsRequirements = false;
                            Debug.Log($"[NPCManager] Conditional schedule '{conditionalSchedule.description}' for {spawnData.npcID}: excluded by flag '{excludeFlag}'");
                            break;
                        }
                    }
                }

                if (meetsRequirements)
                {
                    Debug.Log($"[NPCManager] Using conditional schedule '{conditionalSchedule.description}' (priority {conditionalSchedule.priority}) for {spawnData.npcID}");
                    return conditionalSchedule.scheduleData;
                }
            }
        }

        // Fall back to default schedule
        if (spawnData.scheduleData != null)
        {
            Debug.Log($"[NPCManager] Using default schedule for {spawnData.npcID}");
            return spawnData.scheduleData;
        }

        Debug.LogWarning($"[NPCManager] No applicable schedule found for {spawnData.npcID}");
        return null;
    }

    private List<string> GetGameFlags()
    {
        var interactionSystem = FindObjectOfType<NPCInteractionSystem>();
        if (interactionSystem != null)
            return interactionSystem.GetGameFlags();

        Debug.LogWarning("[NPCManager] NPCInteractionSystem not found - using empty flags list");
        return new List<string>();
    }

    public void UpdateNPCSchedules()
    {
        Debug.Log("[NPCManager] Updating all NPC schedules based on current flags");

        foreach (var npc in spawnedNPCs)
        {
            if (npc == null) continue;

            // Find the spawn data for this NPC
            var spawnData = npcSpawnList.FirstOrDefault(sd => sd.npcID == npc.name.Replace("NPC_", ""));
            if (spawnData != null)
            {
                NPCScheduleData newSchedule = GetApplicableSchedule(spawnData);

                if (newSchedule != null && newSchedule != npc.scheduleData)
                {
                    Debug.Log($"[NPCManager] Switching {spawnData.npcID} from '{npc.scheduleData?.name}' to '{newSchedule.name}'");
                    npc.scheduleData = newSchedule;

                    // Force schedule update based on current time
                    if (dayNightCycle != null)
                    {
                        npc.currentTimeOfDay = dayNightCycle.CurrentTimeOfDay;

                        // Get the new position for the current time from the new schedule
                        float currentTime = dayNightCycle.CurrentTime;
                        Vector2 newPosition = newSchedule.GetPositionForTime(currentTime);

                        // Send movement command to NPC to move to new location
                        var moveCommand = new ScheduleCommand
                        {
                            commandType = ScheduleCommandType.Move,
                            targetPosition = newPosition,
                            behavior = NPCBehavior.Idle,
                            shouldIdleWhenReached = true,
                            canInteract = true,
                            sourceEventHour = -1 // Forced update from schedule change, always run
                        };

                        npc.ReceiveScheduleCommand(moveCommand);
                        npc.ProcessScheduleCommand();

                        Debug.Log($"[NPCManager] Sent move command to {spawnData.npcID} to new position {newPosition} for time {currentTime:F1}");
                    }
                }
            }
        }
    }

    public NPC SpawnNPCAt(GameObject npcPrefab, NPCScheduleData scheduleData, string npcID = null)
    {
        NPCSpawnData tempSpawnData = new NPCSpawnData
        {
            npcPrefab = npcPrefab,
            npcID = npcID ?? System.Guid.NewGuid().ToString(),
            scheduleData = scheduleData,
            spawnAtStart = false
        };

        return SpawnNPC(tempSpawnData);
    }

    /// <summary>
    /// Spawns an NPC at their current scheduled location based on the current game time.
    /// Automatically handles conditional schedules based on game flags.
    /// </summary>
    /// <param name="npcID">The ID of the NPC to spawn</param>
    /// <returns>The spawned NPC, or null if spawn failed</returns>
    public NPC SpawnNPCAtCurrentScheduledLocation(string npcID)
    {
        // Find the spawn data
        var spawnData = npcSpawnList.FirstOrDefault(sd => sd.npcID == npcID);
        if (spawnData == null)
        {
            Debug.LogError($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: No spawn data found for NPC '{npcID}'");
            return null;
        }

        // Check if NPC already exists
        if (GetNPCByID(npcID) != null)
        {
            Debug.LogWarning($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: NPC '{npcID}' already spawned");
            return null;
        }

        // Check spawn conditions
        if (!ShouldSpawnNPC(spawnData))
        {
            Debug.LogWarning($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: Spawn conditions not met for '{npcID}'");
            return null;
        }

        // Get the applicable schedule (handles conditional schedules automatically)
        NPCScheduleData scheduleToUse = GetApplicableSchedule(spawnData);
        if (scheduleToUse == null)
        {
            Debug.LogError($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: No applicable schedule for '{npcID}'");
            return null;
        }

        // Get current time
        if (dayNightCycle == null)
        {
            Debug.LogError($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: DayNightCycle not found");
            return null;
        }

        int currentHour = Mathf.FloorToInt(dayNightCycle.CurrentTime);
        Debug.Log($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: Spawning '{npcID}' for current hour {currentHour}");

        // Find the most recent schedule event before or at current time
        ScheduleEvent currentEvent = FindMostRecentScheduleEvent(scheduleToUse, currentHour);

        Vector2 spawnPosition;
        NPCBehavior spawnBehavior = NPCBehavior.Idle;
        bool shouldIdleWhenReached = true;

        if (currentEvent != null)
        {
            spawnPosition = currentEvent.GetTargetPosition();
            spawnBehavior = currentEvent.behavior;
            shouldIdleWhenReached = currentEvent.shouldIdleWhenReached;
            Debug.Log($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: Using schedule event at hour {currentEvent.hour}, position {spawnPosition}, behavior {spawnBehavior}");
        }
        else
        {
            // No schedule event yet, spawn at home
            spawnPosition = scheduleToUse.GetHomePosition();
            Debug.Log($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: No schedule event found, spawning at home position {spawnPosition}");
        }

        // Spawn the NPC at the calculated position
        GameObject npcGO = Instantiate(spawnData.npcPrefab, spawnPosition, Quaternion.identity, npcParent);
        NPC npc = npcGO.GetComponent<NPC>();

        if (npc == null)
        {
            Debug.LogError($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: Spawned object does not have NPC component!");
            Destroy(npcGO);
            return null;
        }

        // Configure NPC with the applicable schedule
        npc.gameObject.name = $"NPC_{npcID}";
        npc.scheduleData = scheduleToUse;

        // Force schedule update based on current time
        if (dayNightCycle != null)
        {
            npc.currentTimeOfDay = dayNightCycle.CurrentTimeOfDay;
        }

        // Track the NPC
        npc.currentScheduleEventHour = currentEvent != null ? currentEvent.hour : -1;
        spawnedNPCs.Add(npc);

        // Notify systems
        OnNPCSpawned?.Invoke(npc);
        OnNPCListUpdated?.Invoke(spawnedNPCs);

        Debug.Log($"[NPCManager] SpawnNPCAtCurrentScheduledLocation: Successfully spawned '{npc.npcName}' at {spawnPosition}");
        return npc;
    }

    /// <summary>
    /// Finds the most recent schedule event that should have occurred by the given hour.
    /// Returns null if no events have occurred yet (spawn at home).
    /// </summary>
    private ScheduleEvent FindMostRecentScheduleEvent(NPCScheduleData scheduleData, int currentHour)
    {
        if (scheduleData == null || scheduleData.scheduleEvents == null || scheduleData.scheduleEvents.Length == 0)
        {
            return null;
        }

        ScheduleEvent mostRecentEvent = null;

        foreach (var scheduleEvent in scheduleData.scheduleEvents)
        {
            if (scheduleEvent == null) continue;

            // Only consider events at or before current hour
            if (scheduleEvent.hour <= currentHour)
            {
                // If this is the first valid event or it's more recent than the current most recent
                if (mostRecentEvent == null || scheduleEvent.hour > mostRecentEvent.hour)
                {
                    mostRecentEvent = scheduleEvent;
                }
            }
        }

        if (mostRecentEvent == null && scheduleData.scheduleEvents.Length == 1 && scheduleData.scheduleEvents[0] != null)
        {
            mostRecentEvent = scheduleData.scheduleEvents[0];
        }

        return mostRecentEvent;
    }

    public void DespawnNPC(string npcID)
    {
        NPC npc = GetNPCByID(npcID);
        if (npc != null)
        {
            DespawnNPC(npc);
        }
    }

    public void DespawnNPC(NPC npc)
    {
        if (npc == null) return;

        // Remove from tracking lists
        spawnedNPCs.Remove(npc);

        // Notify systems
        OnNPCDespawned?.Invoke(npc);
        OnNPCListUpdated?.Invoke(spawnedNPCs);

        // Destroy the GameObject
        Destroy(npc.gameObject);

        Debug.Log($"NPCManager: Despawned NPC '{npc.npcName}'");
    }

    #endregion

    #region NPC Management

    public NPC GetNPCByID(string npcID)
    {
        return spawnedNPCs.FirstOrDefault(npc => npc != null && npc.gameObject.name.Contains(npcID));
    }

    public NPC GetNPCByName(string npcName)
    {
        return spawnedNPCs.FirstOrDefault(npc => npc.npcName == npcName);
    }

    public List<NPC> GetNPCsByType(NPC.NPCType npcType)
    {
        return spawnedNPCs.Where(npc => npc.npcType == npcType).ToList();
    }

    public List<NPC> GetNPCsInRadius(Vector2 center, float radius)
    {
        return spawnedNPCs.Where(npc =>
            Vector2.Distance(npc.transform.position, center) <= radius).ToList();
    }

    public List<NPC> GetActiveNPCs()
    {
        return new List<NPC>(spawnedNPCs);
    }

    public int GetTotalNPCCount()
    {
        return spawnedNPCs.Count;
    }

    #endregion

    #region Day/Night Integration


    private void OnTimeChanged(float currentTime)
    {
        int hour = Mathf.FloorToInt(currentTime);

        // Only process schedule changes when the hour actually changes
        if (hour != currentHour)
        {
            currentHour = hour;
            ProcessHourlyScheduleUpdate(hour);
        }
    }

    private void ProcessHourlyScheduleUpdate(int hour)
    {
        Debug.Log($"NPCManager: Processing hourly schedule update for hour {hour}");

        // Process each NPC's schedule for this hour
        foreach (var spawnData in npcSpawnList)
        {
            ProcessNPCScheduleForHour(spawnData, hour);
        }

        // Execute any pending schedule commands
        ExecutePendingScheduleCommands();
    }

    private void ProcessNPCScheduleForHour(NPCSpawnData spawnData, int hour)
    {
        // Get the applicable schedule (including conditional ones based on flags)
        NPCScheduleData currentSchedule = GetApplicableSchedule(spawnData);

        if (currentSchedule == null)
        {
            Debug.Log($"[NPC MANAGER DEBUG] No applicable schedule data for {spawnData.npcID}");
            return;
        }

        Debug.Log($"[NPC MANAGER DEBUG] Processing schedule for {spawnData.npcID} using '{currentSchedule.name}' at hour {hour}");

        NPC existingNPC = GetNPCByID(spawnData.npcID);
        if (existingNPC != null && existingNPC.IsCutsceneControlled)
        {
            Debug.Log($"[NPC MANAGER DEBUG] Skipping hourly schedule update for {spawnData.npcID} - NPC is cutscene controlled");
            return;
        }

        bool shouldBeActive = ShouldNPCBeActiveAtHour(currentSchedule, hour);

        Debug.Log($"[NPC MANAGER DEBUG] {spawnData.npcID} - spawnHour: {currentSchedule.spawnHour}, currentHour: {hour}, shouldBeActive: {shouldBeActive}, existingNPC: {(existingNPC != null ? "EXISTS" : "NULL")}");

        if (shouldBeActive && existingNPC == null)
        {
            // Check spawn conditions before spawning during runtime
            if (ShouldSpawnNPC(spawnData))
            {
                if (hour > currentSchedule.spawnHour)
                {
                    Debug.Log($"[NPC MANAGER DEBUG] Spawning {spawnData.npcID} at current scheduled location for hour {hour}");
                    SpawnNPCAtCurrentScheduledLocation(spawnData.npcID);
                }
                else
                {
                    Debug.Log($"[NPC MANAGER DEBUG] Spawning {spawnData.npcID} for hour {hour}");
                    SpawnNPC(spawnData);
                }
            }
            else
            {
                Debug.Log($"[NPC MANAGER DEBUG] Cannot spawn {spawnData.npcID} - required flags not met");
            }
        }
        else if (!shouldBeActive && existingNPC != null)
        {
            Debug.Log($"[NPC MANAGER DEBUG] Sending {spawnData.npcID} home and despawning");
            // Send NPC home and despawn
            Vector2 homePos = currentSchedule.GetHomePosition();
            Debug.Log($"[NPC MANAGER DEBUG] Home position for {spawnData.npcID}: {homePos}");

            var homeCommand = new ScheduleCommand
            {
                commandType = ScheduleCommandType.GoHome,
                targetPosition = homePos
            };

            pendingCommands[existingNPC] = homeCommand;
        }
        else if (shouldBeActive && existingNPC != null)
        {
            Debug.Log($"[NPC MANAGER DEBUG] Checking for schedule event for {spawnData.npcID} at hour {hour} using {currentSchedule.name}");
            // Check if there's a schedule event for this hour in the CURRENT scale
            var scheduleEvent = currentSchedule.GetScheduleEventForHour(hour);

            if (scheduleEvent != null)
            {
                // Safety Check: Only send command if this NPC hasn't already processed this specific event
                if (existingNPC.currentScheduleEventHour == scheduleEvent.hour && existingNPC.scheduleData == currentSchedule)
                {
                    Debug.Log($"[NPC MANAGER DEBUG] ⏭️ Skipping schedule update for {spawnData.npcID} - already following event from hour {scheduleEvent.hour} on current schedule");
                    return;
                }

                Debug.Log($"[NPC MANAGER DEBUG] ✅ Found new schedule event for {spawnData.npcID} (Event Hour: {scheduleEvent.hour}, Current Hour: {hour})");
                Debug.Log($"[NPC MANAGER DEBUG] Event details - Tag: '{scheduleEvent.targetObjectTag}', Name: '{scheduleEvent.targetObjectName}', Behavior: {scheduleEvent.behavior}");

                // This hour has a specific event - execute it
                ScheduleCommandType commandType = scheduleEvent.shouldDespawn ?
                    ScheduleCommandType.GoHome : ScheduleCommandType.Move;

                Vector2 targetPos = scheduleEvent.GetTargetPosition();
                Debug.Log($"[NPC MANAGER DEBUG] Target position for {spawnData.npcID}: {targetPos}");
            
                var scheduleCommand = new ScheduleCommand
                {
                    commandType = commandType,
                    targetPosition = targetPos,
                    behavior = scheduleEvent.behavior,
                    shouldIdleWhenReached = scheduleEvent.shouldIdleWhenReached,
                    canInteract = true, // Always allow interaction unless specified otherwise
                    sourceEventHour = scheduleEvent.hour
                };

                // Update NPC's schedule reference if it changed
                if (existingNPC.scheduleData != currentSchedule)
                {
                    Debug.Log($"[NPC MANAGER DEBUG] Updating NPC internal schedule reference to {currentSchedule.name}");
                    existingNPC.scheduleData = currentSchedule;
                }

                pendingCommands[existingNPC] = scheduleCommand;
                Debug.Log($"[NPC MANAGER DEBUG] ✅ Created {commandType} command for {spawnData.npcID} to position {targetPos}" +
                         (scheduleEvent.shouldDespawn ? " (will despawn on arrival)" : ""));
            }
            else
            {
                Debug.Log($"[NPC MANAGER DEBUG] ⚠️ No schedule event found for {spawnData.npcID} at or before hour {hour} in {currentSchedule.name}");
            }
            // If no specific event for this hour, NPC continues current behavior
        }
    }

    private void ExecutePendingScheduleCommands()
    {
        Debug.Log($"[NPC MANAGER DEBUG] Executing {pendingCommands.Count} pending schedule commands");

        foreach (var kvp in pendingCommands)
        {
            NPC npc = kvp.Key;
            ScheduleCommand command = kvp.Value;

            if (npc != null)
            {
                Debug.Log($"[NPC MANAGER DEBUG] Sending {command.commandType} command to {npc.npcName} for position {command.targetPosition}");
                npc.ReceiveScheduleCommand(command);
            }
            else
            {
                Debug.LogWarning($"[NPC MANAGER DEBUG] Trying to send command to NULL NPC!");
            }
        }

        pendingCommands.Clear();
        Debug.Log($"[NPC MANAGER DEBUG] All pending commands executed and cleared");
    }

    // Public methods for NPCs to interact with the manager
    public void NotifyNPCDestinationReached(NPC npc)
    {
        // Could trigger additional logic here if needed
    }

    public void RequestNPCDespawn(NPC npc)
    {
        Debug.Log($"NPCManager: Despawn requested for NPC {npc.npcName}");
        DespawnNPC(npc);
    }

    private bool ShouldNPCBeActiveAtHour(NPCScheduleData scheduleData, int hour)
    {
        // Bypass schedule checks if a cutscene is playing
        if (MenakSopal.Cutscenes.CutsceneController.Instance != null && MenakSopal.Cutscenes.CutsceneController.Instance.IsPlaying)
        {
            return true;
        }

        // First check if it's past spawn hour
        if (hour < scheduleData.spawnHour)
        {
            return false;
        }

        // Check if there's a despawn event that has already occurred
        if (scheduleData.scheduleEvents != null)
        {
            // Find the most recent event that has occurred (including current hour)
            ScheduleEvent mostRecentEvent = null;
            foreach (var scheduleEvent in scheduleData.scheduleEvents)
            {
                if (scheduleEvent != null && scheduleEvent.hour <= hour)
                {
                    if (mostRecentEvent == null || scheduleEvent.hour > mostRecentEvent.hour)
                    {
                        mostRecentEvent = scheduleEvent;
                    }
                }
            }

            // If the most recent event is a despawn event, NPC should not be active
            if (mostRecentEvent != null && mostRecentEvent.shouldDespawn)
            {
                return false;
            }
        }

        return true;
    }

    private bool ShouldSpawnNPC(NPCSpawnData spawnData)
    {
        // Check required flags (quest integration)
        if (spawnData.requiredFlags != null && spawnData.requiredFlags.Length > 0)
        {
            Debug.Log($"[NPC MANAGER DEBUG] Checking spawn conditions for {spawnData.npcID}:");
            Debug.Log($"  Required flags: [{string.Join(", ", spawnData.requiredFlags)}]");

            if (interactionSystem != null)
            {
                var currentFlags = interactionSystem.GetGameFlags();
                Debug.Log($"  Current flags: [{string.Join(", ", currentFlags)}]");

                foreach (string flag in spawnData.requiredFlags)
                {
                    bool hasFlag = interactionSystem.HasGameFlag(flag);
                    Debug.Log($"  Checking flag '{flag}': {(hasFlag ? "✓ PRESENT" : "✗ MISSING")}");

                    if (!hasFlag)
                    {
                        Debug.Log($"[NPC MANAGER DEBUG] {spawnData.npcID} spawn BLOCKED - missing required flag: {flag}");
                        return false;
                    }
                }
                Debug.Log($"[NPC MANAGER DEBUG] {spawnData.npcID} spawn ALLOWED - all required flags present");
            }
            else
            {
                Debug.LogWarning($"[NPC MANAGER DEBUG] NPCInteractionSystem not found - cannot check flags for {spawnData.npcID}");
                return false; // Can't check flags, don't spawn
            }
        }
        else
        {
            Debug.Log($"[NPC MANAGER DEBUG] {spawnData.npcID} has no required flags - spawn allowed");
        }

        return true;
    }

    #endregion


    #region Utility Methods


    public void RespawnAllNPCsForCurrentState()
    {
        if (dayNightCycle == null)
            dayNightCycle = FindObjectOfType<DayNightCycle>();
        if (interactionSystem == null)
            interactionSystem = FindObjectOfType<NPCInteractionSystem>();

        foreach (NPC npc in spawnedNPCs.ToList())
        {
            if (npc != null)
                DespawnNPC(npc);
        }
        spawnedNPCs.Clear();
        pendingCommands.Clear();

        if (dayNightCycle == null) return;

        int hour = Mathf.FloorToInt(dayNightCycle.CurrentTime);
        currentHour = hour;

        foreach (var spawnData in npcSpawnList)
        {
            if (spawnData == null || !ShouldSpawnNPC(spawnData))
                continue;

            NPCScheduleData applicableSchedule = GetApplicableSchedule(spawnData);
            if (applicableSchedule != null && ShouldNPCBeActiveAtHour(applicableSchedule, hour))
            {
                SpawnNPCAtCurrentScheduledLocation(spawnData.npcID);
            }
        }
    }

    public void ForceUpdateAllNPCs()
    {
        foreach (NPC npc in spawnedNPCs)
        {
            if (npc != null)
            {
                npc.ResetToScheduledBehavior();
            }
        }
    }

    public void SetAllNPCsBehavior(NPCBehavior behavior)
    {
        foreach (NPC npc in spawnedNPCs)
        {
            if (npc != null)
            {
                // This would require implementing a method to force specific behaviors
                switch (behavior)
                {
                    case NPCBehavior.Flee:
                        // Flee behavior is no longer supported in the new system
                        // Force to idle instead
                        npc.ForceBehavior(npc.IdleState);
                        break;
                    case NPCBehavior.Idle:
                        npc.ForceBehavior(npc.IdleState);
                        break;
                    case NPCBehavior.Walk:
                        npc.ForceBehavior(npc.MoveState);
                        break;
                    case NPCBehavior.Interact:
                        npc.ForceBehavior(npc.InteractionState);
                        break;
                        // Work and Sleep behaviors are handled through scheduling
                }
            }
        }
    }

    #endregion

    #region Save/Load System

    [System.Serializable]
    public class NPCManagerSaveData
    {
        public List<string> spawnedNPCIDs;
        public List<Vector2> npcPositions;
        public List<string> npcNames;
    }

    public NPCManagerSaveData GetSaveData()
    {
        NPCManagerSaveData saveData = new NPCManagerSaveData
        {
            spawnedNPCIDs = new List<string>(),
            npcPositions = new List<Vector2>(),
            npcNames = new List<string>()
        };

        foreach (NPC npc in spawnedNPCs)
        {
            if (npc != null)
            {
                // Strip "NPC_" prefix so clean npcID is saved
                string id = npc.gameObject.name.StartsWith("NPC_")
                    ? npc.gameObject.name.Substring(4)
                    : npc.gameObject.name;

                saveData.spawnedNPCIDs.Add(id);
                saveData.npcPositions.Add(npc.transform.position);
                saveData.npcNames.Add(npc.npcName);
            }
        }

        return saveData;
    }

    public void LoadSaveData(NPCManagerSaveData saveData)
    {
        if (saveData == null) return;

        // If save data has no NPCs recorded, don't wipe existing scene NPCs;
        // instead just update their schedules for current time and flags
        if (saveData.spawnedNPCIDs == null || saveData.spawnedNPCIDs.Count == 0)
        {
            UpdateNPCSchedules();
            SyncNPCsToCurrentTime();
            return;
        }

        // Clear existing NPCs
        foreach (NPC npc in spawnedNPCs.ToList())
        {
            if (npc != null)
                DespawnNPC(npc);
        }

        // Respawn NPCs from save data
        for (int i = 0; i < saveData.spawnedNPCIDs.Count; i++)
        {
            string rawID = saveData.spawnedNPCIDs[i];
            string cleanID = rawID.StartsWith("NPC_") ? rawID.Substring(4) : rawID;

            // Find matching spawn data (matches either cleanID or rawID)
            NPCSpawnData spawnData = npcSpawnList.FirstOrDefault(data => data.npcID == cleanID || data.npcID == rawID);
            if (spawnData != null)
            {
                SpawnNPC(spawnData);
            }
            else
            {
                Debug.LogWarning($"[NPCManager] LoadSaveData: No spawn data found for NPC ID '{rawID}' (clean: '{cleanID}')");
            }
        }

        // Sync spawned NPCs to current game time & schedules
        SyncNPCsToCurrentTime();
        UpdateNPCSchedules();
    }

    #endregion

    /// <summary>
    /// Forces all currently spawned NPCs to evaluate the current time and immediately 
    /// travel to wherever they are supposed to be based on their schedule.
    /// </summary>
    public void SyncNPCsToCurrentTime()
    {
        if (dayNightCycle == null) return;

        float currentTime = dayNightCycle.CurrentTime;
        Debug.Log($"[NPCManager] Syncing all NPCs to time: {currentTime}");
        foreach (var npc in spawnedNPCs)
        {
            if (npc == null || npc.scheduleData == null) continue;
            // Find where they are supposed to be right now
            Vector2 correctPosition = npc.scheduleData.GetPositionForTime(currentTime);
            // Command them to move there
            var moveCommand = new ScheduleCommand
            {
                commandType = ScheduleCommandType.Move,
                targetPosition = correctPosition,
                behavior = NPCBehavior.Idle,
                shouldIdleWhenReached = true,
                canInteract = true,
                sourceEventHour = -1 // Forced sync, always run
            };
            npc.ReceiveScheduleCommand(moveCommand);
            npc.ProcessScheduleCommand();
        }

        // Also run the normal hour update to catch any spawns/despawns meant for this exact hour
        int currentHour = Mathf.FloorToInt(currentTime);
        ProcessHourlyScheduleUpdate(currentHour);
    }

    #region Debug and Gizmos

    private void OnDrawGizmosSelected()
    {

        // Draw NPC home positions from schedule data
        Gizmos.color = Color.blue;
        foreach (var spawnData in npcSpawnList)
        {
            if (spawnData.scheduleData != null)
            {
                Vector2 homePos = spawnData.scheduleData.GetHomePosition();
                Gizmos.DrawWireSphere(homePos, 0.5f);

#if UNITY_EDITOR
                UnityEditor.Handles.Label(homePos + Vector2.up * 0.8f, spawnData.npcID);
#endif
            }
        }

    }

    private void Update()
    {
        if (showDebugInfo && Application.isPlaying)
        {
            // Debug GUI can be added here for runtime information
        }
    }

    #endregion
}

[System.Serializable]
public struct ScheduleCommand
{
    public ScheduleCommandType commandType;
    public Vector2 targetPosition;
    public NPCBehavior behavior;
    public bool shouldIdleWhenReached;
    public bool canInteract;
    public int sourceEventHour; // Tracks which schedule event this command came from
}

public enum ScheduleCommandType
{
    Move,
    Idle,
    GoHome,
    Despawn
}