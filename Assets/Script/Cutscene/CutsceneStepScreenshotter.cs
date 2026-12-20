using System.Collections;
using System.IO;
using UnityEngine;

namespace MenakSopal.Cutscenes
{
    /// <summary>
    /// Automatically captures a screenshot for each step of a playing cutscene.
    /// Attach this component to any active GameObject in the scene (e.g., CutsceneController).
    /// Output format: step_{number}_{cutscene-name}.png
    /// </summary>
    public class CutsceneStepScreenshotter : MonoBehaviour
    {
        public enum CaptureTiming
        {
            OnStepStart,
            OnStepComplete,
            Both
        }

        [Header("Capture Settings")]
        [SerializeField] private bool captureEnabled = true;
        [SerializeField] private CaptureTiming captureTiming = CaptureTiming.OnStepStart;
        [Tooltip("Optional delay (in seconds) before capturing after the event fires, allowing UI/camera changes to render.")]
        [SerializeField] private float captureDelaySeconds = 0.1f;
        [Tooltip("If non-empty, only capture cutscenes whose cutsceneID contains this string (case-insensitive).")]
        [SerializeField] private string cutsceneIdFilter = "";

        [Header("Naming & Output")]
        [Tooltip("Folder name relative to the project root (next to Assets/).")]
        [SerializeField] private string outputFolderName = "CutsceneScreenshots";
        [SerializeField] private int zeroPadDigits = 2;
        [SerializeField] private bool oneBasedStepNumber = false;
        [SerializeField] private int superSize = 1;

        [Header("Debug")]
        [SerializeField] private bool logCaptures = true;

        private void OnEnable()
        {
            CutsceneEvents.OnStepStarted += HandleStepStarted;
            CutsceneEvents.OnStepCompleted += HandleStepCompleted;
        }

        private void OnDisable()
        {
            CutsceneEvents.OnStepStarted -= HandleStepStarted;
            CutsceneEvents.OnStepCompleted -= HandleStepCompleted;
        }

        private void HandleStepStarted(CutsceneData cutscene, CutsceneStep step, int index)
        {
            if (!ShouldCapture(cutscene)) return;
            if (captureTiming == CaptureTiming.OnStepStart || captureTiming == CaptureTiming.Both)
            {
                string suffix = captureTiming == CaptureTiming.Both ? "_start" : "";
                StartCoroutine(CaptureAtEndOfFrame(cutscene, index, suffix));
            }
        }

        private void HandleStepCompleted(CutsceneData cutscene, CutsceneStep step, int index)
        {
            if (!ShouldCapture(cutscene)) return;
            if (captureTiming == CaptureTiming.OnStepComplete || captureTiming == CaptureTiming.Both)
            {
                string suffix = captureTiming == CaptureTiming.Both ? "_end" : "";
                StartCoroutine(CaptureAtEndOfFrame(cutscene, index, suffix));
            }
        }

        private bool ShouldCapture(CutsceneData cutscene)
        {
            if (!captureEnabled || cutscene == null) return false;
            if (!string.IsNullOrEmpty(cutsceneIdFilter))
            {
                string id = cutscene.cutsceneID ?? "";
                if (id.IndexOf(cutsceneIdFilter, System.StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }
            return true;
        }

        private IEnumerator CaptureAtEndOfFrame(CutsceneData cutscene, int index, string suffix)
        {
            if (captureDelaySeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(captureDelaySeconds);
            }

            yield return new WaitForEndOfFrame();

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.persistentDataPath;
            string outputDir = Path.Combine(projectRoot, outputFolderName);
            Directory.CreateDirectory(outputDir);

            int displayNumber = oneBasedStepNumber ? index + 1 : index;
            string numberStr = displayNumber.ToString($"D{Mathf.Max(1, zeroPadDigits)}");
            string safeCutsceneName = SanitizeFileName(string.IsNullOrEmpty(cutscene.cutsceneID) ? cutscene.name : cutscene.cutsceneID);

            string fileName = $"step_{numberStr}_{safeCutsceneName}{suffix}.png";
            string fullPath = Path.Combine(outputDir, fileName);

            ScreenCapture.CaptureScreenshot(fullPath, Mathf.Max(1, superSize));

            if (logCaptures)
            {
                Debug.Log($"[CutsceneStepScreenshotter] Saved: {fullPath}");
            }
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name;
        }
    }
}

