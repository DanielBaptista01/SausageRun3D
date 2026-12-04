using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.InGameV26
{
    /// <summary>
    /// Applies master gain with AudioListener, music/effects gain with per-AudioSource
    /// tracking so fades and short effects from legacy directors are not replaced.
    /// No audio clips, AudioSource playback states or existing AudioMixer routes change.
    /// </summary>
    [DefaultExecutionOrder(15000)]
    public sealed class SRAudioVolumesV26 : MonoBehaviour
    {
        public const string MasterPref = "SR_V26_Master";
        public const string MusicPref = "SR_V26_Music";
        public const string EffectsPref = "SR_V26_Effects";
        public const string PreviousMasterPref = "SR_V25_Master";
        public const string PreviousMusicPref = "SR_V25_Music";
        public const string PreviousEffectsPref = "SR_V25_Sfx";

        [Range(0f, 1f)] public float master = 0.90f;
        [Range(0f, 1f)] public float music = 0.70f;
        [Range(0f, 1f)] public float effects = 0.85f;
        [Tooltip("Optional override: explicitly classify these AudioSources as music.")]
        public AudioSource[] explicitMusicSources;
        [Tooltip("Optional override: explicitly classify these AudioSources as effects.")]
        public AudioSource[] explicitEffectSources;
        public bool showDiagnostics;

        private sealed class SourceState
        {
            public float original;
            public float applied;
            public AudioClip clip;
            public bool music;
        }

        private readonly Dictionary<AudioSource, SourceState> sources = new Dictionary<AudioSource, SourceState>();
        private readonly List<AudioSource> stale = new List<AudioSource>();
        private float nextScan;
        private bool ready;
        private float lastMaster = -1f;

        public static float Read(string pref, string old, float defaultValue)
        {
            if (PlayerPrefs.HasKey(pref)) return Mathf.Clamp01(PlayerPrefs.GetFloat(pref));
            if (PlayerPrefs.HasKey(old)) return Mathf.Clamp01(PlayerPrefs.GetFloat(old));
            return defaultValue;
        }

        private void Awake()
        {
            master = Read(MasterPref, PreviousMasterPref, master);
            music = Read(MusicPref, PreviousMusicPref, music);
            effects = Read(EffectsPref, PreviousEffectsPref, effects);
            ready = true;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            nextScan = 0f;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            // Restore the base source levels on component removal.
            foreach (var kv in sources)
                if (kv.Key) kv.Key.volume = Mathf.Clamp01(kv.Value.original);
            sources.Clear();
            if (ready && Mathf.Approximately(AudioListener.volume, lastMaster))
                AudioListener.volume = 1f;
        }

        public void SetMaster(float value)
        {
            master = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterPref, master);
            ApplyLevels();
            PlayerPrefs.Save();
        }
        public void SetMusic(float value)
        {
            music = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicPref, music);
            ApplyLevels();
            PlayerPrefs.Save();
        }
        public void SetEffects(float value)
        {
            effects = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectsPref, effects);
            ApplyLevels();
            PlayerPrefs.Save();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextScan)
            {
                ScanSources();
                nextScan = Time.unscaledTime + 0.65f;
            }
            ApplyLevels();
        }

        private void ScanSources()
        {
            AudioSource[] list = FindObjectsOfType<AudioSource>(true);
            foreach (AudioSource source in list)
            {
                if (!source || sources.ContainsKey(source)) continue;
                sources.Add(source, new SourceState
                {
                    original = source.volume,
                    applied = source.volume,
                    music = IsMusic(source),
                    clip = source.clip
                });
            }

            stale.Clear();
            foreach (var kv in sources)
                if (!kv.Key) stale.Add(kv.Key);
            foreach (var key in stale)
                sources.Remove(key);
        }

        public int MusicSources { get { int n = 0; foreach (var s in sources.Values) if (s.music) n++; return n; } }
        public int EffectSources { get { int n = 0; foreach (var s in sources.Values) if (!s.music) n++; return n; } }

        private bool IsMusic(AudioSource source)
        {
            if (explicitMusicSources != null)
                foreach (var s in explicitMusicSources) if (s == source) return true;
            if (explicitEffectSources != null)
                foreach (var s in explicitEffectSources) if (s == source) return false;

            string clipName = source.clip ? source.clip.name.ToLowerInvariant() : "";
            string objectName = source.gameObject.name.ToLowerInvariant();
            string mix = clipName + " " + objectName;
            string[] words = { "music", "musica", "música", "trilha", "ambient", "ambiente", "chase", "suspense", "persegu", "inspection", "inspec", "investig", "bgm", "soundtrack", "tema_" };
            foreach (string word in words)
                if (mix.Contains(word)) return true;

            // When a music director owns the source (as in AudioV23), classify as music.
            Transform current = source.transform;
            for (int depth = 0; current && depth < 5; depth++, current = current.parent)
            {
                var scripts = current.GetComponents<MonoBehaviour>();
                foreach (var script in scripts)
                    if (script && script.GetType().Name == "SRMusicDirectorV23") return true;
            }
            return source.loop && source.clip && source.clip.length > 20f && source.spatialBlend < 0.5f;
        }

        private void ApplyLevels()
        {
            if (!ready) return;
            // AudioListener controls the real final master output (including 2D and 3D sound).
            if (!Mathf.Approximately(AudioListener.volume, master) || !Mathf.Approximately(lastMaster, master))
                AudioListener.volume = master;
            lastMaster = master;

            foreach (var entry in sources)
            {
                AudioSource src = entry.Key;
                if (!src) continue;
                SourceState state = entry.Value;
                if (src.clip != state.clip)
                {
                    state.clip = src.clip;
                    state.music = IsMusic(src);
                }

                // A legacy music director may change src.volume every frame to perform fades.
                // Detect the new value as a new base instead of multiplying the already scaled value.
                if (Mathf.Abs(src.volume - state.applied) > 0.0008f)
                    state.original = src.volume;
                float gain = state.music ? music : effects;
                float expected = Mathf.Clamp01(state.original * gain);
                if (Mathf.Abs(src.volume - expected) > 0.0005f)
                    src.volume = expected;
                state.applied = expected;
            }
        }
    }
}
