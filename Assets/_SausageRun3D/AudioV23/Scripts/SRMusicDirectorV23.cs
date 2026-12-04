using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // V23.6: Chase > proximity suspense > Search > ORIGINAL V23 ambient.
    // Kept same class/namespace, existing serialized fields and public hooks used by V23.
    // No changes to MariaAI, Scooby controller, clips, prefab, FBX or physical movement.
    [DisallowMultipleComponent]
    public sealed class SRMusicDirectorV23 : MonoBehaviour
    {
        public enum MusicMode { Automatico, Ambiente, Inspecao, Perseguicao }

        [Header("Musicas originais - Audio 2D")]
        public AudioClip ambientMusic, inspectionMusic, inspectionPulse, chaseMusic;
        [Header("Personagens")]
        public Transform maria, scooby;
        public SRCharacterAudioV23 mariaAudio;
        [Header("Direcao musical")]
        public MusicMode mode = MusicMode.Automatico;
        [Range(0f, 1f)] public float musicVolume = .40f;
        [Min(.5f)] public float chaseMaxDistance = 15f;
        [Min(.1f)] public float crossfadeSeconds = 2.4f;
        public bool automaticIntensity = true;
        [Range(0f, 1f)] public float manualSuspenseIntensity = .5f;

        [Header("V23.5 - Suspense quando Maria esta perto (independente de investigar)")]
        [Tooltip("Habilita suspense por distancia entre Maria e Scooby, inclusive se Maria estiver parada.")]
        public bool enableProximitySuspense = true;
        [Tooltip("Suspense comeca quando a distancia fica menor ou igual a esta (metros Unity).")]
        [Min(0.75f)] public float proximityEnterDistance = 13f;
        [Tooltip("Suspense termina somente depois desta distancia (maior que entrar, para evitar oscilacao).")]
        [Min(1f)] public float proximityExitDistance = 16f;
        [Tooltip("Suspense atinge o maximo gradualmente nesta distancia.")]
        [Min(.25f)] public float proximityFullIntensityDistance = 2.5f;
        [Tooltip("Tempo aproximado de subida da intensidade de ameaca.")]
        [Range(.1f, 4f)] public float proximityFadeInSeconds = 1.2f;
        [Tooltip("Tempo aproximado de descida quando Maria se afasta.")]
        [Range(.1f, 5f)] public float proximityFadeOutSeconds = 1.6f;

        private AudioSource ambient, inspect, pulse, chase;
        private bool overridesActive;
        private bool explicitlyChasing, explicitlyInspecting;
        private float currentIntensity;
        private float previousModeTime;
        private MusicMode activeMode = MusicMode.Ambiente;
        private bool started;
        private bool proximityActive;
        private float proximityIntensity;
        private float currentDistance = float.PositiveInfinity;

        public MusicMode CurrentMode { get { return activeMode; } }
        public float Intensity { get { return currentIntensity; } }
        public bool ProximityThreatActive { get { return proximityActive; } }
        public float ProximityIntensity { get { return proximityIntensity; } }
        public float CurrentDistance { get { return currentDistance; } }

        private void Awake()
        {
            ambient = CreateSource("SR_Musica_Ambiente_V23", ambientMusic);
            inspect = CreateSource("SR_Musica_Inspecao_V23", inspectionMusic);
            pulse = CreateSource("SR_Musica_Pulso_Suspense_V23", inspectionPulse);
            chase = CreateSource("SR_Musica_Perseguicao_V23", chaseMusic);
        }

        private AudioSource CreateSource(string title, AudioClip clip)
        {
            Transform existing = transform.Find(title);
            GameObject go;
            if (existing) go = existing.gameObject;
            else { go = new GameObject(title); go.transform.SetParent(transform, false); }
            AudioSource s = go.GetComponent<AudioSource>();
            if (!s) s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            return s;
        }

        private void Start()
        {
            double at = AudioSettings.dspTime + .25;
            foreach (AudioSource a in new[] { ambient, inspect, pulse, chase })
                if (a && a.clip) a.PlayScheduled(at);
            started = true;
            previousModeTime = Time.time;
        }

        private void UpdateProximity()
        {
            float dt = Mathf.Max(0f, Time.deltaTime);
            if (!enableProximitySuspense || !maria || !scooby)
            {
                currentDistance = float.PositiveInfinity;
                proximityActive = false;
                proximityIntensity = Mathf.MoveTowards(proximityIntensity, 0f,
                    dt / Mathf.Max(.1f, proximityFadeOutSeconds));
                return;
            }

            currentDistance = Vector3.Distance(maria.position, scooby.position);
            float enter = Mathf.Max(.75f, proximityEnterDistance);
            float exit = Mathf.Max(enter + .5f, proximityExitDistance);
            float full = Mathf.Clamp(proximityFullIntensityDistance, .25f, enter - .1f);

            if (!proximityActive && currentDistance <= enter) proximityActive = true;
            else if (proximityActive && currentDistance >= exit) proximityActive = false;

            float raw = proximityActive ? Mathf.Clamp01((exit - currentDistance) / (exit - full)) : 0f;
            // SmoothStep removes hard jumps at the ends of the gradient.
            raw = raw * raw * (3f - 2f * raw);
            float seconds = raw > proximityIntensity ? proximityFadeInSeconds : proximityFadeOutSeconds;
            proximityIntensity = Mathf.MoveTowards(proximityIntensity, raw, dt / Mathf.Max(.1f, seconds));
        }

        private MusicMode DetermineMode()
        {
            // Explicit/manual pursuit retains precedence over distance-based suspense.
            if (mode == MusicMode.Perseguicao || (overridesActive && explicitlyChasing))
                return MusicMode.Perseguicao;

            bool isChaseInAuto = mode == MusicMode.Automatico && !overridesActive &&
                mariaAudio && mariaAudio.IsRunning && currentDistance <= chaseMaxDistance;
            if (isChaseInAuto) return MusicMode.Perseguicao;

            // Distance is checked BEFORE manual Ambient / AI calm/search states.
            // This is deliberate: nearby Maria means suspense even while Idle.
            if (proximityActive) return MusicMode.Inspecao;

            if (mode != MusicMode.Automatico) return mode;
            if (overridesActive)
                return explicitlyInspecting ? MusicMode.Inspecao : MusicMode.Ambiente;
            if (mariaAudio && (mariaAudio.IsInvestigating || ContainsAlert(mariaAudio.CurrentAnimation)))
                return MusicMode.Inspecao;
            return MusicMode.Ambiente;
        }

        private static bool ContainsAlert(string clip)
        {
            return !string.IsNullOrEmpty(clip) && clip.ToLowerInvariant().Contains("alert");
        }

        private void Update()
        {
            UpdateProximity();
            if (!started) return;

            MusicMode next = DetermineMode();
            if (next != activeMode) { activeMode = next; previousModeTime = Time.time; }

            float near = proximityIntensity;
            float swell = (Mathf.Sin((Time.time - previousModeTime) * .43f) + 1f) * .5f;
            float targetIntensity = automaticIntensity ?
                Mathf.Clamp01(.20f + .42f * near + .38f * swell) : manualSuspenseIntensity;
            currentIntensity = Mathf.MoveTowards(currentIntensity, targetIntensity, Time.deltaTime * .35f);

            float factor = 1f - Mathf.Exp(-4f * Time.deltaTime / Mathf.Max(.1f, crossfadeSeconds));
            float mv = Mathf.Clamp01(musicVolume);
            Mix(ambient, activeMode == MusicMode.Ambiente ? .46f * mv : .05f * mv, factor);
            float suspenseBoost = proximityActive ? Mathf.Lerp(.43f, .60f, near) : .45f;
            Mix(inspect, activeMode == MusicMode.Inspecao ? suspenseBoost * mv : 0f, factor);
            Mix(pulse, activeMode == MusicMode.Inspecao ? (.05f + .34f * currentIntensity) * mv : 0f, factor);
            Mix(chase, activeMode == MusicMode.Perseguicao ? .60f * mv : 0f, factor);
            if (pulse) pulse.pitch = Mathf.Lerp(.90f, 1.11f, currentIntensity);
            if (chase) chase.pitch = activeMode == MusicMode.Perseguicao ? Mathf.Lerp(1f, 1.065f, near) : 1f;
        }

        private static void Mix(AudioSource s, float vol, float t)
        {
            if (s) s.volume = Mathf.Lerp(s.volume, vol, t);
        }

        // Original V23 API remains intact for existing animation events and gameplay.
        public void OnMariaChaseStarted() { overridesActive = true; explicitlyChasing = true; explicitlyInspecting = false; }
        public void OnMariaInvestigationStarted() { overridesActive = true; explicitlyChasing = false; explicitlyInspecting = true; }
        public void OnMariaCalmedDown() { overridesActive = true; explicitlyChasing = false; explicitlyInspecting = false; }
        public void UseAutomaticStateDetection() { overridesActive = false; mode = MusicMode.Automatico; }
        public void PlayAmbientMusic() { mode = MusicMode.Ambiente; }
        public void PlayChaseMusic() { mode = MusicMode.Perseguicao; }
        public void PlayInspectionMusic() { mode = MusicMode.Inspecao; }
    }
}
