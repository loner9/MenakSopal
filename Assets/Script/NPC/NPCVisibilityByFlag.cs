using UnityEngine;

namespace MenakSopal.NPCs
{
    /// <summary>
    /// Controls NPC GameObject visibility based on story flags.
    /// Can show an NPC after a story event (e.g., after chase) or hide an NPC when an event completes.
    /// </summary>
    public class NPCVisibilityByFlag : MonoBehaviour
    {
        [Header("Required Flags (Must ALL be present to show NPC)")]
        [Tooltip("Story flags that must exist for this NPC to appear (e.g. 'play_after_chase_cutscene' or 'chase_completed')")]
        [SerializeField] private string[] requiredFlags;

        [Header("Exclude Flags (Must NOT be present to show NPC)")]
        [Tooltip("If any of these flags exist, this NPC will be hidden")]
        [SerializeField] private string[] excludeFlags;

        [Header("Settings")]
        [Tooltip("Target GameObject to toggle (defaults to this GameObject if unassigned)")]
        [SerializeField] private GameObject targetObject;

        private void Awake()
        {
            if (targetObject == null) targetObject = gameObject;
        }

        private void Start()
        {
            EvaluateVisibility();
            
            // Listen for runtime flag changes
            FlagMonitorSystem.OnFlagChanged += HandleFlagChanged;
        }

        private void OnDestroy()
        {
            FlagMonitorSystem.OnFlagChanged -= HandleFlagChanged;
        }

        private void HandleFlagChanged(string flagName, bool isAdded)
        {
            EvaluateVisibility();
        }

        public void EvaluateVisibility()
        {
            bool shouldBeActive = true;

            // Check required flags
            if (requiredFlags != null && requiredFlags.Length > 0)
            {
                foreach (string flag in requiredFlags)
                {
                    if (!string.IsNullOrEmpty(flag) && !FlagMonitorSystem.HasFlag(flag))
                    {
                        shouldBeActive = false;
                        break;
                    }
                }
            }

            // Check exclude flags
            if (shouldBeActive && excludeFlags != null && excludeFlags.Length > 0)
            {
                foreach (string flag in excludeFlags)
                {
                    if (!string.IsNullOrEmpty(flag) && FlagMonitorSystem.HasFlag(flag))
                    {
                        shouldBeActive = false;
                        break;
                    }
                }
            }

            if (targetObject != null)
            {
                targetObject.SetActive(shouldBeActive);
            }
        }
    }
}
