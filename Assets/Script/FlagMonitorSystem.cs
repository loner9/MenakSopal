using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Efficient event-driven flag monitoring system for triggering actions based on flag changes.
/// Uses Unity Events and C# Actions for performance-optimized flag watching.
/// 
/// Usage Examples:
/// - FlagMonitorSystem.WatchFlagAdded("water_crisis_discovered", () => StartQuest("DamConstruction"));
/// - FlagMonitorSystem.WatchFlag("is_daytime", (isAdded) => SetLighting(isAdded));
/// - FlagMonitorSystem.UnwatchFlag("completed_quest");
/// </summary>
public class FlagMonitorSystem : MonoBehaviour
{
    [Header("Debug Settings")]
    [SerializeField] private bool enableDebugLogs = true;
    [SerializeField] private bool showWatcherCount = false;
    
    // Event system for flag changes
    public static event Action<string> OnFlagAdded;
    public static event Action<string> OnFlagRemoved;
    public static event Action<string, bool> OnFlagChanged; // flag, isAdded
    
    // Dictionary of flag watchers for efficient lookup
    private static Dictionary<string, List<FlagWatcher>> flagWatchers = new Dictionary<string, List<FlagWatcher>>();
    
    // Instance reference for MonoBehaviour access
    private static FlagMonitorSystem instance;
    
    public static FlagMonitorSystem Instance 
    { 
        get 
        { 
            if (instance == null)
            {
                instance = FindObjectOfType<FlagMonitorSystem>();
                if (instance == null)
                {
                    GameObject go = new GameObject("FlagMonitorSystem");
                    instance = go.AddComponent<FlagMonitorSystem>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        } 
    }
    
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("[FlagMonitor] System initialized");
        }
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }
    
    #region Flag Watching Registration
    
    /// <summary>
    /// Register a watcher for a specific flag. Triggers immediately if flag already exists.
    /// </summary>
    /// <param name="flagName">The flag to watch</param>
    /// <param name="callback">Callback with bool parameter (true = added, false = removed)</param>
    /// <param name="triggerIfExists">If true, triggers callback immediately if flag already exists</param>
    public static void WatchFlag(string flagName, Action<bool> callback, bool triggerIfExists = true)
    {
        if (string.IsNullOrEmpty(flagName) || callback == null) 
        {
            Debug.LogWarning("[FlagMonitor] Cannot watch flag: invalid parameters");
            return;
        }
        
        FlagWatcher watcher = new FlagWatcher(flagName, callback, triggerIfExists);
        
        if (!flagWatchers.ContainsKey(flagName))
        {
            flagWatchers[flagName] = new List<FlagWatcher>();
        }
        
        flagWatchers[flagName].Add(watcher);
        
        // Trigger immediately if flag already exists
        if (triggerIfExists && HasFlag(flagName))
        {
            try
            {
                callback.Invoke(true);
            }
            catch (Exception e)
            {
                Debug.LogError($"[FlagMonitor] Error in immediate callback for '{flagName}': {e}");
            }
        }
        
        if (Instance.enableDebugLogs)
        {
            Debug.Log($"[FlagMonitor] Registered watcher for flag: {flagName} (Total watchers: {GetWatcherCount(flagName)})");
        }
    }
    
    /// <summary>
    /// Register a watcher that only triggers when flag is added (not removed)
    /// </summary>
    /// <param name="flagName">The flag to watch</param>
    /// <param name="callback">Callback to execute when flag is added</param>
    /// <param name="triggerIfExists">If true, triggers callback immediately if flag already exists</param>
    public static void WatchFlagAdded(string flagName, Action callback, bool triggerIfExists = true)
    {
        if (callback == null) return;
        
        WatchFlag(flagName, (isAdded) => {
            if (isAdded) callback.Invoke();
        }, triggerIfExists);
    }
    
    /// <summary>
    /// Register a watcher that only triggers when flag is removed
    /// </summary>
    /// <param name="flagName">The flag to watch</param>
    /// <param name="callback">Callback to execute when flag is removed</param>
    public static void WatchFlagRemoved(string flagName, Action callback)
    {
        if (callback == null) return;
        
        WatchFlag(flagName, (isAdded) => {
            if (!isAdded) callback.Invoke();
        }, false);
    }
    
    /// <summary>
    /// Remove all watchers for a specific flag
    /// </summary>
    /// <param name="flagName">The flag to stop watching</param>
    public static void UnwatchFlag(string flagName)
    {
        if (flagWatchers.ContainsKey(flagName))
        {
            int count = flagWatchers[flagName].Count;
            flagWatchers.Remove(flagName);
            if (Instance.enableDebugLogs)
            {
                Debug.Log($"[FlagMonitor] Removed {count} watchers for flag: {flagName}");
            }
        }
    }
    
    /// <summary>
    /// Remove a specific callback from flag watchers
    /// </summary>
    /// <param name="flagName">The flag to stop watching</param>
    /// <param name="callback">The specific callback to remove</param>
    public static void UnwatchFlag(string flagName, Action<bool> callback)
    {
        if (flagWatchers.ContainsKey(flagName))
        {
            int beforeCount = flagWatchers[flagName].Count;
            flagWatchers[flagName].RemoveAll(w => w.callback == callback);
            int afterCount = flagWatchers[flagName].Count;
            
            if (flagWatchers[flagName].Count == 0)
            {
                flagWatchers.Remove(flagName);
            }
            
            if (Instance.enableDebugLogs && beforeCount != afterCount)
            {
                Debug.Log($"[FlagMonitor] Removed specific watcher for flag: {flagName}");
            }
        }
    }
    
    #endregion
    
    #region Flag Change Notifications
    
    /// <summary>
    /// Call this when a flag is added to trigger all registered watchers
    /// </summary>
    /// <param name="flagName">The flag that was added</param>
    public static void NotifyFlagAdded(string flagName)
    {
        if (string.IsNullOrEmpty(flagName)) return;
        
        // Trigger specific flag watchers
        if (flagWatchers.TryGetValue(flagName, out var watchers))
        {
            watchers.RemoveAll(w => !IsWatcherAlive(w));
            var snapshot = watchers.ToArray();
            foreach (var watcher in snapshot)
            {
                try
                {
                    watcher.callback?.Invoke(true);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[FlagMonitor] Error in flag watcher for '{flagName}': {e}");
                }
            }
        }
        
        // Trigger global events
        OnFlagAdded?.Invoke(flagName);
        OnFlagChanged?.Invoke(flagName, true);
        FlagEvents.RaiseFlagAdded(flagName);
        
        if (Instance.enableDebugLogs)
        {
            Debug.Log($"[FlagMonitor] Flag added: {flagName} (Triggered {GetWatcherCount(flagName)} watchers)");
        }
    }
    
    /// <summary>
    /// Call this when a flag is removed to trigger all registered watchers
    /// </summary>
    /// <param name="flagName">The flag that was removed</param>
    public static void NotifyFlagRemoved(string flagName)
    {
        if (string.IsNullOrEmpty(flagName)) return;
        
        // Trigger specific flag watchers
        if (flagWatchers.TryGetValue(flagName, out var watchers))
        {
            watchers.RemoveAll(w => !IsWatcherAlive(w));
            var snapshot = watchers.ToArray();
            foreach (var watcher in snapshot)
            {
                try
                {
                    watcher.callback?.Invoke(false);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[FlagMonitor] Error in flag watcher for '{flagName}': {e}");
                }
            }
        }
        
        // Trigger global events
        OnFlagRemoved?.Invoke(flagName);
        OnFlagChanged?.Invoke(flagName, false);
        FlagEvents.RaiseFlagRemoved(flagName);
        
        if (Instance.enableDebugLogs)
        {
            Debug.Log($"[FlagMonitor] Flag removed: {flagName} (Triggered {GetWatcherCount(flagName)} watchers)");
        }
    }

    /// <summary>
    /// Called when save data is loaded to update persistent flag watchers (triggerIfExists == true)
    /// without re-triggering one-time actions, cutscenes, or mutating flag collections.
    /// </summary>
    public static void NotifyFlagsLoaded(IEnumerable<string> loadedFlags)
    {
        if (loadedFlags == null) return;

        CleanupDeadWatchers();

        HashSet<string> loadedSet = new HashSet<string>(loadedFlags);

        foreach (var flag in loadedSet)
        {
            if (flagWatchers.TryGetValue(flag, out var watchers))
            {
                watchers.RemoveAll(w => !IsWatcherAlive(w));
                var snapshot = watchers.ToArray();
                foreach (var watcher in snapshot)
                {
                    if (watcher.triggerIfExists && IsWatcherAlive(watcher))
                    {
                        try
                        {
                            watcher.callback?.Invoke(true);
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[FlagMonitor] Error in loaded flag callback for '{flag}': {e}");
                        }
                    }
                }
            }
        }
    }
    
    #endregion
    
    #region Flag State Queries
    
    /// <summary>
    /// Check if a flag currently exists (queries NPCInteractionSystem)
    /// </summary>
    /// <param name="flagName">The flag to check</param>
    /// <returns>True if flag exists</returns>
    public static bool HasFlag(string flagName)
    {
        var interactionSystem = FindObjectOfType<NPCInteractionSystem>();
        return interactionSystem != null && interactionSystem.HasGameFlag(flagName);
    }
    
    /// <summary>
    /// Get all current flags (for debugging purposes)
    /// </summary>
    /// <returns>List of all current flags</returns>
    public static List<string> GetAllFlags()
    {
        var interactionSystem = FindObjectOfType<NPCInteractionSystem>();
        if (interactionSystem != null)
        {
            // Note: This requires a public getter for gameFlags in NPCInteractionSystem
            // For now, returns empty list - implement based on your needs
            return new List<string>();
        }
        return new List<string>();
    }
    
    #endregion
    
    #region Utility Methods
    
    /// <summary>
    /// Get count of watchers for a specific flag (for debugging)
    /// </summary>
    /// <param name="flagName">The flag to check</param>
    /// <returns>Number of watchers for this flag</returns>
    public static int GetWatcherCount(string flagName)
    {
        return flagWatchers.ContainsKey(flagName) ? flagWatchers[flagName].Count : 0;
    }
    
    /// <summary>
    /// Get total number of active watchers (for debugging)
    /// </summary>
    /// <returns>Total number of active watchers</returns>
    public static int GetTotalWatcherCount()
    {
        int total = 0;
        foreach (var kvp in flagWatchers)
        {
            total += kvp.Value.Count;
        }
        return total;
    }
    
    /// <summary>
    /// Get all watched flags (for debugging)
    /// </summary>
    /// <returns>List of all flags being watched</returns>
    public static List<string> GetWatchedFlags()
    {
        return new List<string>(flagWatchers.Keys);
    }
    
    /// <summary>
    /// Clear all watchers (useful for scene transitions)
    /// </summary>
    public static void ClearAllWatchers()
    {
        int totalCleared = GetTotalWatcherCount();
        flagWatchers.Clear();
        if (Instance.enableDebugLogs)
        {
            Debug.Log($"[FlagMonitor] Cleared {totalCleared} flag watchers");
        }
    }

    /// <summary>
    /// Check if a watcher callback target is still alive (not destroyed by Unity).
    /// </summary>
    public static bool IsWatcherAlive(FlagWatcher watcher)
    {
        if (watcher == null || watcher.callback == null) return false;
        return IsDelegateAlive(watcher.callback);
    }

    /// <summary>
    /// Recursively check if a delegate target or any captured Unity object in a closure is still alive.
    /// </summary>
    public static bool IsDelegateAlive(Delegate del)
    {
        if (del == null) return false;
        var visited = new HashSet<object>();
        return CheckDelegateAlive(del, visited, 0);
    }

    private static bool CheckDelegateAlive(Delegate del, HashSet<object> visited, int depth)
    {
        if (del == null || depth > 10) return true;
        if (!visited.Add(del)) return true;

        foreach (var sub in del.GetInvocationList())
        {
            object target = sub.Target;
            if (target == null) continue; // Static method

            if (target is UnityEngine.Object uo)
            {
                if (uo == null) return false;
            }
            else
            {
                if (!visited.Add(target)) continue;

                Type t = target.GetType();
                var fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var field in fields)
                {
                    if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))
                    {
                        var val = field.GetValue(target) as UnityEngine.Object;
                        if (!ReferenceEquals(val, null) && val == null)
                        {
                            return false;
                        }
                    }
                    else if (typeof(Delegate).IsAssignableFrom(field.FieldType))
                    {
                        var childDel = field.GetValue(target) as Delegate;
                        if (childDel != null && !CheckDelegateAlive(childDel, visited, depth + 1))
                        {
                            return false;
                        }
                    }
                    else if (field.FieldType.IsClass && field.FieldType != typeof(string))
                    {
                        if (field.FieldType.Name.Contains("<") || field.FieldType.IsDefined(typeof(CompilerGeneratedAttribute), false))
                        {
                            var nested = field.GetValue(target);
                            if (nested != null && !CheckClosureAlive(nested, visited, depth + 1))
                            {
                                return false;
                            }
                        }
                    }
                }
            }
        }

        return true;
    }

    private static bool CheckClosureAlive(object target, HashSet<object> visited, int depth)
    {
        if (target == null || depth > 10) return true;
        if (target is UnityEngine.Object uo)
        {
            return uo != null;
        }
        if (!visited.Add(target)) return true;

        Type t = target.GetType();
        var fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var field in fields)
        {
            if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))
            {
                var val = field.GetValue(target) as UnityEngine.Object;
                if (!ReferenceEquals(val, null) && val == null)
                {
                    return false;
                }
            }
            else if (typeof(Delegate).IsAssignableFrom(field.FieldType))
            {
                var childDel = field.GetValue(target) as Delegate;
                if (childDel != null && !CheckDelegateAlive(childDel, visited, depth + 1))
                {
                    return false;
                }
            }
            else if (field.FieldType.IsClass && field.FieldType != typeof(string))
            {
                if (field.FieldType.Name.Contains("<") || field.FieldType.IsDefined(typeof(CompilerGeneratedAttribute), false))
                {
                    var nested = field.GetValue(target);
                    if (nested != null && !CheckClosureAlive(nested, visited, depth + 1))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Remove any watchers whose target objects have been destroyed.
    /// </summary>
    public static void CleanupDeadWatchers()
    {
        List<string> keysToRemove = null;
        foreach (var kvp in flagWatchers)
        {
            kvp.Value.RemoveAll(w => !IsWatcherAlive(w));
            if (kvp.Value.Count == 0)
            {
                if (keysToRemove == null) keysToRemove = new List<string>();
                keysToRemove.Add(kvp.Key);
            }
        }

        if (keysToRemove != null)
        {
            foreach (var key in keysToRemove)
            {
                flagWatchers.Remove(key);
            }
        }
    }

    /// <summary>
    /// Unregister all watchers that belong to a specific owner object (e.g. called in OnDestroy).
    /// </summary>
    public static void UnregisterWatchersFor(object owner)
    {
        if (owner == null) return;
        List<string> keysToRemove = null;
        foreach (var kvp in flagWatchers)
        {
            kvp.Value.RemoveAll(w => IsWatcherOwnedBy(w, owner));
            if (kvp.Value.Count == 0)
            {
                if (keysToRemove == null) keysToRemove = new List<string>();
                keysToRemove.Add(kvp.Key);
            }
        }

        if (keysToRemove != null)
        {
            foreach (var key in keysToRemove)
            {
                flagWatchers.Remove(key);
            }
        }
    }

    private static bool IsWatcherOwnedBy(FlagWatcher watcher, object owner)
    {
        if (watcher == null || watcher.callback == null || owner == null) return false;
        var visited = new HashSet<object>();
        return CheckDelegateOwnedBy(watcher.callback, owner, visited, 0);
    }

    private static bool IsDelegateOwnedBy(Delegate del, object owner)
    {
        if (del == null || owner == null) return false;
        var visited = new HashSet<object>();
        return CheckDelegateOwnedBy(del, owner, visited, 0);
    }

    private static bool CheckDelegateOwnedBy(Delegate del, object owner, HashSet<object> visited, int depth)
    {
        if (del == null || owner == null || depth > 10) return false;
        if (!visited.Add(del)) return false;

        foreach (var sub in del.GetInvocationList())
        {
            object target = sub.Target;
            if (target == null) continue;

            if (IsMatchingOwner(target, owner))
            {
                return true;
            }

            // If target is a UnityEngine.Object (e.g. MonoBehaviour) and not the owner,
            // it is a separate Unity component/object — NOT a closure capturing owner.
            // Do NOT reflect on its fields, which could inspect entire game components and cause infinite recursion.
            if (target is UnityEngine.Object)
            {
                continue;
            }

            if (!visited.Add(target)) continue;

            Type t = target.GetType();
            var fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var field in fields)
            {
                object val = field.GetValue(target);
                if (val == null) continue;

                if (IsMatchingOwner(val, owner))
                {
                    return true;
                }

                if (val is Delegate childDel)
                {
                    if (CheckDelegateOwnedBy(childDel, owner, visited, depth + 1))
                    {
                        return true;
                    }
                }
                else if (val.GetType().IsClass && val.GetType() != typeof(string))
                {
                    if (CheckClosureOwnedBy(val, owner, visited, depth + 1))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool CheckClosureOwnedBy(object target, object owner, HashSet<object> visited, int depth)
    {
        if (target == null || owner == null || depth > 10) return false;
        if (IsMatchingOwner(target, owner)) return true;
        if (target is UnityEngine.Object) return false;
        if (!visited.Add(target)) return false;

        Type t = target.GetType();
        // Closures generated by compiler have '<' in name or CompilerGeneratedAttribute
        if (!t.Name.Contains("<") && !t.IsDefined(typeof(CompilerGeneratedAttribute), false))
        {
            return false;
        }

        var fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var field in fields)
        {
            object val = field.GetValue(target);
            if (val == null) continue;

            if (IsMatchingOwner(val, owner))
            {
                return true;
            }

            if (val is Delegate childDel)
            {
                if (CheckDelegateOwnedBy(childDel, owner, visited, depth + 1))
                {
                    return true;
                }
            }
            else if (val.GetType().IsClass && val.GetType() != typeof(string))
            {
                if (CheckClosureOwnedBy(val, owner, visited, depth + 1))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsMatchingOwner(object target, object owner)
    {
        if (ReferenceEquals(target, owner))
        {
            return true;
        }
        if (target is UnityEngine.Object uoTarget && owner is UnityEngine.Object uoOwner)
        {
            return uoTarget == uoOwner;
        }
        return false;
    }
    
    #endregion
    
    #region Unity Lifecycle

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CleanupDeadWatchers();
    }
    
    private void Update()
    {
        // Show watcher count in debug mode
        if (showWatcherCount && enableDebugLogs)
        {
            int totalWatchers = GetTotalWatcherCount();
            if (totalWatchers > 0)
            {
                Debug.Log($"[FlagMonitor] Active watchers: {totalWatchers} for {flagWatchers.Count} flags");
            }
        }
    }
    
    private void OnDestroy()
    {
        if (instance == this)
        {
            ClearAllWatchers();
            instance = null;
        }
    }
    
    #endregion
}

/// <summary>
/// Internal class to store flag watcher information
/// </summary>
[System.Serializable]
public class FlagWatcher
{
    public string flagName;
    public Action<bool> callback;
    public bool triggerIfExists;
    
    public FlagWatcher(string flagName, Action<bool> callback, bool triggerIfExists = true)
    {
        this.flagName = flagName;
        this.callback = callback;
        this.triggerIfExists = triggerIfExists;
    }
}