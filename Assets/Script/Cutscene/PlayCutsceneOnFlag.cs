using UnityEngine;
using MenakSopal.Cutscenes;

namespace MenakSopal.Cutscenes
{
    /// <summary>
    /// Checks if a story flag is set when a scene loads, and automatically plays a CutsceneData asset.
    /// Place this script on a GameObject in SceneAwal (or any target scene).
    /// </summary>
    public class PlayCutsceneOnFlag : MonoBehaviour
    {
        [Header("Settings")]
        [Tooltip("Story flag that triggers this cutscene (e.g. 'play_after_chase_cutscene')")]
        [SerializeField] private string triggerFlag = "play_after_chase_cutscene";

        [Tooltip("CutsceneData asset to play when scene loads")]
        [SerializeField] private CutsceneData cutsceneData;

        [Tooltip("Remove story flag after cutscene plays so it doesn't repeat when re-entering the scene")]
        [SerializeField] private bool consumeFlagOnPlay = true;

        [Tooltip("Delay in seconds before launching cutscene after scene load")]
        [SerializeField] private float startDelay = 0.5f;

        private bool hasTriggered = false;
        private bool isSubscribed = false;

        private void Start()
        {
            if (FlagMonitorSystem.HasFlag(triggerFlag))
            {
                Invoke(nameof(PlayCutscene), startDelay);
            }
        }

        private void OnDestroy()
        {
            if (isSubscribed)
            {
                CutsceneEvents.OnCutsceneCompleted -= HandleCutsceneEnded;
                CutsceneEvents.OnCutsceneSkipped -= HandleCutsceneEnded;
                isSubscribed = false;
            }
        }

        private void PlayCutscene()
        {
            if (hasTriggered) return;

            if (CutsceneController.Instance != null && cutsceneData != null)
            {
                hasTriggered = true;

                if (consumeFlagOnPlay && !isSubscribed)
                {
                    CutsceneEvents.OnCutsceneCompleted += HandleCutsceneEnded;
                    CutsceneEvents.OnCutsceneSkipped += HandleCutsceneEnded;
                    isSubscribed = true;
                }

                CutsceneController.Instance.PlayCutscene(cutsceneData);
            }
            else
            {
                Debug.LogWarning($"[PlayCutsceneOnFlag] CutsceneController or CutsceneData missing for flag: '{triggerFlag}'");
            }
        }

        private void HandleCutsceneEnded(CutsceneData endedCutscene)
        {
            if (endedCutscene != cutsceneData) return;

            if (isSubscribed)
            {
                CutsceneEvents.OnCutsceneCompleted -= HandleCutsceneEnded;
                CutsceneEvents.OnCutsceneSkipped -= HandleCutsceneEnded;
                isSubscribed = false;
            }

            if (consumeFlagOnPlay)
            {
                var npcSystem = FindFirstObjectByType<NPCInteractionSystem>();
                if (npcSystem != null && npcSystem.HasGameFlag(triggerFlag))
                {
                    npcSystem.RemoveGameFlag(triggerFlag);
                }
            }
        }
    }
}
