using System.Collections.Generic;
using UnityEngine;

namespace MenakSopal.Audio
{
    [CreateAssetMenu(fileName = "SoundLibrary", menuName = "Audio/Sound Library")]
    public class SoundLibrary : ScriptableObject
    {
        [System.Serializable]
        public class SoundGroup
        {
            public string groupName;
            public List<AudioClip> clips = new List<AudioClip>();

            [Range(0f, 1f)] public float volume = 1f;
            [Range(0.1f, 3f)] public float pitch = 1f;

            [Header("Variation")]
            [Range(0f, 0.5f)] public float volumeVariance = 0.1f;
            [Range(0f, 0.5f)] public float pitchVariance = 0.1f;

            [Header("BGM Ducking")]
            public bool duckMusic = false;
            [Range(0.1f, 1f)] public float duckVolumeMultiplier = 0.5f;
            [Tooltip("Hold duration in seconds. 0 = auto (max(0.15s, clip.length * 0.70)).")]
            public float duckHoldDuration = 0f;

            public AudioClip GetRandomClip()
            {
                if (clips == null || clips.Count == 0) return null;

                int validCount = 0;
                for (int i = 0; i < clips.Count; i++)
                {
                    if (clips[i] != null) validCount++;
                }

                if (validCount == 0) return null;

                int targetIndex = Random.Range(0, validCount);
                for (int i = 0; i < clips.Count; i++)
                {
                    if (clips[i] == null) continue;
                    if (targetIndex == 0) return clips[i];
                    targetIndex--;
                }

                return null;
            }
        }

        public List<SoundGroup> soundGroups = new List<SoundGroup>();

        public SoundGroup GetSoundGroup(string name)
        {
            return soundGroups.Find(g => g.groupName == name);
        }
    }
}
