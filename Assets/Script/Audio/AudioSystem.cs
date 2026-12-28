using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace MenakSopal.Audio
{
    [System.Serializable]
    public class MusicTrackGain
    {
        public AudioClip clip;
        public string trackName;
        [Range(0.1f, 3f)] public float gain = 1f;
    }

    public class AudioSystem : MonoBehaviour
    {
        public static AudioSystem Instance { get; private set; }

        [Header("References")]
        [SerializeField] private SoundLibrary library;

        [Header("Channels")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource sfxSourcePrefab;
        [SerializeField] private int initialSfxPoolSize = 10;

        [Header("Volume Settings")]
        [Tooltip("Default volume used when no saved preference exists (0.0 to 1.0)")]
        [Range(0f, 1f)] public float defaultMasterVolume = 1f;
        [Range(0f, 1f)] public float defaultMusicVolume = 0.6f;
        [Range(0f, 1f)] public float defaultSFXVolume = 1f;

        [Header("BGM Mix Synergy & Ducking")]
        [Tooltip("Global headroom ceiling applied to BGM so SFX stay clearly audible even at 100/100 sliders.")]
        [Range(0.2f, 1f)] public float musicMixScale = 0.50f;
        [SerializeField] private float duckFadeDownDuration = 0.08f;
        [SerializeField] private float duckRecoverDuration = 0.60f;
        [SerializeField] private List<MusicTrackGain> musicTrackGains = new List<MusicTrackGain>();

        [HideInInspector] public float masterVolume = 1f;
        [HideInInspector] public float musicVolume = 1f;
        [HideInInspector] public float sfxVolume = 1f;

        private List<AudioSource> sfxPool = new List<AudioSource>();
        private Dictionary<string, float> sfxCooldowns = new Dictionary<string, float>();
        private Dictionary<AudioClip, float> clipCooldowns = new Dictionary<AudioClip, float>();
        private Dictionary<string, float> stateDuckMultipliers = new Dictionary<string, float>();
        private Coroutine musicFadeCoroutine;

        private float currentTrackGain = 1f;
        private float musicFadeFactor = 1f;
        private float currentStingerDuck = 1f;
        private float targetStingerDuck = 1f;
        private float stingerDuckUntil = -1f;
        private float currentStateDuck = 1f;

        private const string MASTER_VOL_KEY = "Audio_MasterVolume";
        private const string MUSIC_VOL_KEY = "Audio_MusicVolume";
        private const string SFX_VOL_KEY = "Audio_SFXVolume";

        private static readonly (string name, float gain)[] DefaultTrackGains = new[]
        {
            ("PagidiSawah_menu_music", 0.85f),
            ("Peaceful_Town", 0.80f),
            ("Warrior_Fight-G", 0.75f),
            ("spiritual", 2.00f),
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            LoadVolumeSettings();
            InitializePool();
            if (musicSource != null && musicSource.clip != null)
            {
                currentTrackGain = ResolveTrackGain(musicSource.clip);
            }
            ApplyMusicVolume();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (stingerDuckUntil >= 0f && Time.unscaledTime >= stingerDuckUntil)
            {
                targetStingerDuck = 1f;
                stingerDuckUntil = -1f;
            }

            float desiredStateDuck = 1f;
            foreach (var kvp in stateDuckMultipliers)
            {
                if (kvp.Value < desiredStateDuck)
                {
                    desiredStateDuck = kvp.Value;
                }
            }

            float stingerRate = targetStingerDuck < currentStingerDuck
                ? 1f / Mathf.Max(0.01f, duckFadeDownDuration)
                : 1f / Mathf.Max(0.01f, duckRecoverDuration);
            currentStingerDuck = Mathf.MoveTowards(currentStingerDuck, targetStingerDuck, stingerRate * dt);

            float stateRate = desiredStateDuck < currentStateDuck
                ? 1f / Mathf.Max(0.01f, duckFadeDownDuration)
                : 1f / Mathf.Max(0.01f, duckRecoverDuration);
            currentStateDuck = Mathf.MoveTowards(currentStateDuck, desiredStateDuck, stateRate * dt);

            ApplyMusicVolume();
        }

        private void LoadVolumeSettings()
        {
            float fallbackMaster = defaultMasterVolume > 0.001f ? defaultMasterVolume : 1f;
            float fallbackMusic = defaultMusicVolume > 0.001f ? defaultMusicVolume : 0.60f;
            float fallbackSFX = defaultSFXVolume > 0.001f ? defaultSFXVolume : 0.8f;

            masterVolume = PlayerPrefs.GetFloat(MASTER_VOL_KEY, fallbackMaster);
            musicVolume = PlayerPrefs.GetFloat(MUSIC_VOL_KEY, fallbackMusic);
            sfxVolume = PlayerPrefs.GetFloat(SFX_VOL_KEY, fallbackSFX);
        }

        public void ResetToDefaultVolumes()
        {
            PlayerPrefs.DeleteKey(MASTER_VOL_KEY);
            PlayerPrefs.DeleteKey(MUSIC_VOL_KEY);
            PlayerPrefs.DeleteKey(SFX_VOL_KEY);

            masterVolume = defaultMasterVolume > 0.001f ? defaultMasterVolume : 1f;
            musicVolume = defaultMusicVolume > 0.001f ? defaultMusicVolume : 0.60f;
            sfxVolume = defaultSFXVolume > 0.001f ? defaultSFXVolume : 0.8f;

            ApplyMusicVolume();
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(MASTER_VOL_KEY, masterVolume);
            PlayerPrefs.Save();
            ApplyMusicVolume();
        }

        public void SetMusicVolume(float volume)
        {
            musicVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(MUSIC_VOL_KEY, musicVolume);
            PlayerPrefs.Save();
            ApplyMusicVolume();
        }

        public void SetSFXVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(SFX_VOL_KEY, sfxVolume);
            PlayerPrefs.Save();
        }

        public float GetEffectiveMusicVolume() => musicVolume * masterVolume;
        public float GetEffectiveSFXVolume() => sfxVolume * masterVolume;

        public float GetTargetMusicVolume()
        {
            float duckMult = Mathf.Min(currentStateDuck, currentStingerDuck);
            return Mathf.Clamp01(musicVolume * masterVolume * musicMixScale * currentTrackGain * duckMult);
        }

        public void SetMusicDuckState(string key, float multiplier)
        {
            if (string.IsNullOrEmpty(key)) return;
            stateDuckMultipliers[key] = Mathf.Clamp(multiplier, 0.1f, 1f);
        }

        public void ClearMusicDuckState(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            stateDuckMultipliers.Remove(key);
        }

        public void DuckMusicTemporarily(float multiplier, float holdDuration)
        {
            float clampedMult = Mathf.Clamp(multiplier, 0.1f, 1f);
            float hold = Mathf.Max(0.15f, holdDuration);
            float newUntil = Time.unscaledTime + hold;

            if (stingerDuckUntil >= 0f && Time.unscaledTime < stingerDuckUntil)
            {
                targetStingerDuck = Mathf.Min(targetStingerDuck, clampedMult);
                stingerDuckUntil = Mathf.Max(stingerDuckUntil, newUntil);
            }
            else
            {
                targetStingerDuck = clampedMult;
                stingerDuckUntil = newUntil;
            }
        }

        private float ResolveTrackGain(AudioClip clip)
        {
            if (clip == null) return 1f;

            if (musicTrackGains != null)
            {
                for (int i = 0; i < musicTrackGains.Count; i++)
                {
                    var entry = musicTrackGains[i];
                    if (entry != null && entry.clip == clip)
                        return Mathf.Clamp(entry.gain, 0.1f, 3f);
                }

                string clipName = clip.name;
                if (!string.IsNullOrEmpty(clipName))
                {
                    for (int i = 0; i < musicTrackGains.Count; i++)
                    {
                        var entry = musicTrackGains[i];
                        if (entry != null && !string.IsNullOrEmpty(entry.trackName) &&
                            (string.Equals(clipName, entry.trackName, System.StringComparison.OrdinalIgnoreCase) ||
                             clipName.IndexOf(entry.trackName, System.StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            return Mathf.Clamp(entry.gain, 0.1f, 3f);
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(clip.name))
            {
                for (int i = 0; i < DefaultTrackGains.Length; i++)
                {
                    var def = DefaultTrackGains[i];
                    if (string.Equals(clip.name, def.name, System.StringComparison.OrdinalIgnoreCase) ||
                        clip.name.IndexOf(def.name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return def.gain;
                    }
                }
            }

            return 1f;
        }

        private void ApplyMusicVolume()
        {
            if (musicSource != null)
            {
                musicSource.volume = Mathf.Clamp01(GetTargetMusicVolume() * musicFadeFactor);
            }
        }


        private void InitializePool()
        {
            // Auto-create or instantiate music source if it's a prefab
            if (musicSource == null)
            {
                GameObject musicGO = new GameObject("MusicSource");
                musicGO.transform.SetParent(transform);
                musicSource = musicGO.AddComponent<AudioSource>();
                musicSource.loop = true;
                musicSource.playOnAwake = false;
            }
            else if (!musicSource.gameObject.scene.IsValid())
            {
                // If it's a prefab, we must instantiate it to use it in the scene
                AudioSource instance = Instantiate(musicSource, transform);
                instance.name = "MusicSource_Instance";
                musicSource = instance;
            }

            musicSource.gameObject.SetActive(true);
            musicSource.enabled = true;

            // Safety check: Don't pool the music source or the system itself
            if (sfxSourcePrefab != null && (sfxSourcePrefab == musicSource || sfxSourcePrefab.gameObject == gameObject))
            {
                Debug.LogError("[AudioSystem] SfxSourcePrefab cannot be the same as MusicSource or the AudioSystem itself! Resetting to default.");
                sfxSourcePrefab = null;
            }

            // Ensure we have a prefab to pool
            if (sfxSourcePrefab == null)
            {
                GameObject prefabGO = new GameObject("DefaultSFXSource");
                prefabGO.transform.SetParent(transform);
                sfxSourcePrefab = prefabGO.AddComponent<AudioSource>();
                sfxSourcePrefab.playOnAwake = false;
                prefabGO.SetActive(false);
            }

            for (int i = 0; i < initialSfxPoolSize; i++)
            {
                CreateNewPoolSource();
            }
        }

        private AudioSource CreateNewPoolSource()
        {
            AudioSource newSource = Instantiate(sfxSourcePrefab, transform);
            newSource.gameObject.SetActive(false);
            sfxPool.Add(newSource);
            return newSource;
        }

        private AudioSource GetAvailableSfxSource()
        {
            foreach (var source in sfxPool)
            {
                if (source != null && !source.gameObject.activeInHierarchy)
                {
                    source.gameObject.SetActive(true);
                    source.enabled = true; // Ensure component is enabled
                    return source;
                }
            }

            // Expand pool if needed
            var newSource = CreateNewPoolSource();
            newSource.gameObject.SetActive(true);
            newSource.enabled = true;
            return newSource;
        }

        // SFX Playback
        public void PlaySFX(string soundName)
        {
            if (string.IsNullOrEmpty(soundName) || library == null) return;
            var group = library.GetSoundGroup(soundName);
            if (group == null)
            {
                Debug.LogWarning($"[AudioSystem] Sound '{soundName}' not found in library.");
                return;
            }

            AudioClip clip = group.GetRandomClip();
            if (clip == null) return;

            if (group.duckMusic)
            {
                float holdDuration = group.duckHoldDuration > 0f
                    ? group.duckHoldDuration
                    : Mathf.Max(0.15f, clip.length * 0.70f);
                DuckMusicTemporarily(group.duckVolumeMultiplier, holdDuration);
            }

            AudioSource source = GetAvailableSfxSource();

            float baseVol = group.volume + Random.Range(-group.volumeVariance, group.volumeVariance);
            float finalVolume = Mathf.Clamp01(baseVol * GetEffectiveSFXVolume());
            float finalPitch = Mathf.Max(0.1f, group.pitch + Random.Range(-group.pitchVariance, group.pitchVariance));

            source.pitch = finalPitch;
            source.PlayOneShot(clip, finalVolume);
            
            float duration = clip.length / Mathf.Max(0.1f, Mathf.Abs(finalPitch));
            StartCoroutine(ReturnToPool(source, duration));
        }

        public void PlaySFX(AudioClip clip, float volumeScale = 1f, float pitch = 1f, float pitchVariance = 0f)
        {
            if (clip == null) return;

            AudioSource source = GetAvailableSfxSource();

            float finalVolume = Mathf.Clamp01(volumeScale * GetEffectiveSFXVolume());
            float finalPitch = pitchVariance > 0f
                ? pitch + Random.Range(-pitchVariance, pitchVariance)
                : pitch;
            finalPitch = Mathf.Max(0.1f, finalPitch);

            source.pitch = finalPitch;
            source.PlayOneShot(clip, finalVolume);

            float duration = clip.length / Mathf.Max(0.1f, Mathf.Abs(finalPitch));
            StartCoroutine(ReturnToPool(source, duration));
        }

        public void PlaySFXWithCooldown(string soundName, float cooldown = 0.08f)
        {
            if (string.IsNullOrEmpty(soundName)) return;

            float now = Time.unscaledTime;
            if (sfxCooldowns.TryGetValue(soundName, out float nextAllowed) && now < nextAllowed)
            {
                return;
            }

            sfxCooldowns[soundName] = now + Mathf.Max(0f, cooldown);
            PlaySFX(soundName);
        }

        public void PlaySFXWithCooldown(AudioClip clip, float cooldown = 0.08f, float volumeScale = 1f, float pitch = 1f, float pitchVariance = 0f)
        {
            if (clip == null) return;

            float now = Time.unscaledTime;
            if (clipCooldowns.TryGetValue(clip, out float nextAllowed) && now < nextAllowed)
            {
                return;
            }

            clipCooldowns[clip] = now + Mathf.Max(0f, cooldown);
            PlaySFX(clip, volumeScale, pitch, pitchVariance);
        }

        private IEnumerator ReturnToPool(AudioSource source, float delay)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.05f, delay));
            if (source != null)
            {
                source.Stop();
                source.gameObject.SetActive(false);
            }
        }

        // Music Playback
        public void PlayMusic(string soundName, float fadeDuration = 1.0f)
        {
            if (string.IsNullOrEmpty(soundName) || library == null) return;
            var group = library.GetSoundGroup(soundName);
            if (group == null)
            {
                Debug.LogWarning($"[AudioSystem] Music '{soundName}' not found in library.");
                return;
            }

            AudioClip clip = group.GetRandomClip();
            if (clip != null)
            {
                PlayMusic(clip, fadeDuration);
            }
        }

        public void PlayMusic(AudioClip clip, float fadeDuration = 1.0f)
        {
            if (musicSource == null || clip == null) return;

            // Defensive: Always ensure musicSource is enabled and active before checking isPlaying
            musicSource.gameObject.SetActive(true);
            musicSource.enabled = true;

            if (musicSource.clip == clip && musicSource.isPlaying) return;

            if (musicFadeCoroutine != null) StopCoroutine(musicFadeCoroutine);
            musicFadeCoroutine = StartCoroutine(CrossFadeMusic(clip, fadeDuration));
        }

        public void StopMusic(float fadeDuration = 0.5f)
        {
            if (musicSource == null) return;
            if (musicFadeCoroutine != null) StopCoroutine(musicFadeCoroutine);
            musicFadeCoroutine = StartCoroutine(FadeOutMusic(fadeDuration));
        }

        private IEnumerator FadeOutMusic(float duration)
        {
            float startFade = musicFadeFactor;
            if (duration > 0.001f && musicSource.isPlaying)
            {
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    musicFadeFactor = Mathf.Lerp(startFade, 0f, t / duration);
                    ApplyMusicVolume();
                    yield return null;
                }
            }
            musicSource.Stop();
            musicFadeFactor = 0f;
            ApplyMusicVolume();
            musicFadeCoroutine = null;
        }

        private IEnumerator CrossFadeMusic(AudioClip newClip, float duration)
        {
            float startFade = musicFadeFactor;

            // Fade Out
            if (musicSource.isPlaying && duration > 0.001f)
            {
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    musicFadeFactor = Mathf.Lerp(startFade, 0f, t / duration);
                    ApplyMusicVolume();
                    yield return null;
                }
            }

            musicSource.Stop();
            musicSource.clip = newClip;
            currentTrackGain = ResolveTrackGain(newClip);

            // CRITICAL: Ensure it is active AND enabled before Play()
            musicSource.gameObject.SetActive(true);
            musicSource.enabled = true;

            musicFadeFactor = 0f;
            ApplyMusicVolume();
            musicSource.Play();

            // Fade In
            if (duration > 0.001f)
            {
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    musicFadeFactor = Mathf.Lerp(0f, 1f, t / duration);
                    ApplyMusicVolume();
                    yield return null;
                }
            }
            musicFadeFactor = 1f;
            ApplyMusicVolume();
            musicFadeCoroutine = null;
        }
    }
}
