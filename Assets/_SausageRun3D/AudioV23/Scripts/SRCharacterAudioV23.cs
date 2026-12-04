using System;
using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // V23.4: moderate run-step boost and automatic landing Foley after a real fall.
    // Keeps V23.3 ground checks; preserves sound hooks, music, AI, and movement API.
    // Does not change Animator, movement, colliders, camera, or MariaAI.
    [DisallowMultipleComponent]
    public sealed class SRCharacterAudioV23 : MonoBehaviour
    {
        public enum ActorKind { Maria, Scooby }
        [Header("Identidade e referencias")]
        public ActorKind actorKind = ActorKind.Maria;
        public Transform movementRoot;
        public Animator visualAnimator;
        [Header("Passos - variacoes")] public AudioClip[] walkSteps;
        public AudioClip[] runSteps;
        [Header("Maria")]
        public AudioClip alertSound, searchSound, catchSound, mariaJump, mariaCrouch;
        [Tooltip("Som opcional de pouso da Maria. Sem clip, usa uma pisada natural importada com pitch mais grave.")]
        public AudioClip mariaLand;
        public AudioClip[] childVoices;
        public AudioClip childGiggle;
        [Header("Scooby")]
        public AudioClip scoobyJump, scoobyLand, scoobyCrouch, biteSound, hangSound;
        public AudioClip[] dogBarks, dogGrowls;
        public AudioClip dogWhine, dogPant, dogSniff;
        [Header("Ajustes 3D")]
        [Range(0, 1)] public float characterVolume = 0.65f;
        public float minAudibleDistance = 1.7f;
        public float maxAudibleDistance = 18f;
        public bool enableSteps = true;
        [Header("V23.3 | Passos no chao (sem modificar movimentos)")]
        [Tooltip("Sons de passos so em contato com o piso; para plataformas, o piso deve ter Collider nao-trigger.")]
        public bool requireGroundContact = true;
        [Tooltip("Distancia vertical tolerada entre a base do collider do ator e o piso.")]
        [Range(0.06f, 0.30f)] public float footGroundTolerance = 0.13f;
        [Header("Cadencia - Maria")]
        [Range(0.30f, 1.0f)] public float mariaWalkMinInterval = 0.54f;
        [Range(0.20f, 0.70f)] public float mariaRunMinInterval = 0.34f;
        [Range(0.20f, 1.25f)] public float mariaWalkDistance = 0.53f;
        [Range(0.20f, 1.35f)] public float mariaRunDistance = 0.62f;
        [Header("Cadencia - Scooby")]
        [Range(0.30f, 1.0f)] public float scoobyWalkMinInterval = 0.48f;
        [Range(0.20f, 0.70f)] public float scoobyRunMinInterval = 0.32f;
        [Range(0.20f, 1.25f)] public float scoobyWalkDistance = 0.43f;
        [Range(0.20f, 1.35f)] public float scoobyRunDistance = 0.53f;
        [Tooltip("Evita um passo ao pousar, antes de caminhar novamente.")]
        [Range(0.04f, 0.30f)] public float landingStepDelay = 0.14f;
        [Header("V23.4 | Corrida e aterrissagem")]
        [Tooltip("Ganho SOMENTE dos passos de corrida. 1.15 = 15% a mais, sem aumentar a caminhada.")]
        [Range(0.8f, 1.4f)] public float runFootstepGain = 1.15f;
        [Tooltip("Ativa pouso automatico ao tocar o chao depois de salto ou queda real.")]
        public bool automaticLandingSound = true;
        [Tooltip("Tempo minimo no ar antes de considerar um impacto. Evita sons em degraus e pequenas irregularidades.")]
        [Range(0.08f, 0.5f)] public float minAirTimeForLanding = 0.16f;
        [Tooltip("Altura minima que o personagem desceu desde o ponto mais alto no ar.")]
        [Range(0.07f, 0.5f)] public float minLandingDrop = 0.17f;
        [Tooltip("Velocidade minima de descida no ar (m/s) para detectar impacto mesmo em salto baixo.")]
        [Range(0.5f, 3.5f)] public float minLandingDownSpeed = 1.10f;
        [Tooltip("Volume base do impacto. Ajustado levemente pela altura / velocidade de queda.")]
        [Range(0f, 1f)] public float landingBaseVolume = 0.72f;
        [Tooltip("Evita impactos repetidos quando o detector do solo oscila.")]
        [Range(0.15f, 1f)] public float landingSoundCooldown = 0.40f;
        public bool enableOccasionalVoices = true;
        [Tooltip("Apenas teste opcional com Input Manager antigo. Desativado por padrao para nao tocar por teclas sem uma acao real.")]
        public bool fallbackToLegacyPlayerKeys = false;

        [NonSerialized] private AudioSource actionSource;
        [NonSerialized] private AudioSource stepSource;
        [NonSerialized] private AudioSource landingSource;
        private Vector3 previousPosition;
        private float distanceSinceStep;
        private float nextVoiceTime;
        private float lastBarkTime = -100f;
        private float lastAlertTime = -100f;
        private float lastSearchTime = -100f;
        private float lastBiteTime = -100f;
        private float lastJumpTime = -100f;
        private float filteredSpeed;
        private bool lastGroundedState = true;
        private bool hasPrevious;
        private bool legacyInputUnavailable;
        private string previousAction = "";
        private string currentClipName = "";
        private bool running;
        private bool searching;
        private int variation;
        private readonly RaycastHit[] groundRayHits = new RaycastHit[32];
        private Collider cachedBodyCollider;
        private Renderer cachedFootRenderer;
        private CharacterController cachedController;
        private bool groundSourcesCached;
        private bool wasGrounded;
        private bool trackingAir;
        private float secondsInAir;
        private float highestAirY;
        private float fastestDescent;
        private float lastLandingSoundTime = -100f;
        private float lastStepTime = -100f;
        private float noStepsBefore;
        private bool gameplayGroundedValue;
        private float gameplayGroundedStamp = -100f;
        public bool IsGrounded { get; private set; }
        public float LastStepTime { get { return lastStepTime; } }

        // Optional high-priority hook from the actual character controller.
        // Call EACH Update or FixedUpdate while you wish to override the physical probe.
        // If calls stop, the physics probe resumes after 0.20 seconds automatically.
        public void SetGroundedFromGameplay(bool grounded)
        {
            gameplayGroundedValue = grounded;
            gameplayGroundedStamp = Time.time;
            if (!grounded) CutOffSteps();
        }

        public float MovementSpeed { get { return filteredSpeed; } }
        public bool IsRunning { get { return running; } }
        public bool IsInvestigating { get { return searching; } }
        public string CurrentAnimation { get { return currentClipName; } }

        private void Awake()
        {
            if (!movementRoot) movementRoot = transform;
            ResolveAnimator();
            actionSource = EnsureAudioSource("SRAudio_Acoes_V23", false);
            stepSource = EnsureAudioSource("SRAudio_Passos_V23", false);
            landingSource = EnsureAudioSource("SRAudio_Queda_V23", false);
            nextVoiceTime = Time.time + UnityEngine.Random.Range(11f, 19f);
            variation = UnityEngine.Random.Range(0, 999);
        }
        private void OnEnable()
        {
            hasPrevious = false;
            previousAction = "";
            distanceSinceStep = 0f;
            lastStepTime = -100f;
            wasGrounded = false;
            IsGrounded = false;
            noStepsBefore = 0f;
            groundSourcesCached = false;
            trackingAir = false;
            secondsInAir = 0f;
            highestAirY = 0f;
            fastestDescent = 0f;
            lastLandingSoundTime = -100f;
        }
        private void OnDisable() { CutOffSteps(); }
        private void CutOffSteps()
        {
            distanceSinceStep = 0f;
            if (stepSource && stepSource.isPlaying) stepSource.Stop();
        }
        private void ResolveAnimator()
        {
            if (visualAnimator && visualAnimator.enabled && visualAnimator.gameObject.activeInHierarchy) return;
            visualAnimator = null;
            Animator[] anims = GetComponentsInChildren<Animator>(true);
            // Prefer V21 over the legacy V17 when the scene retains both.
            foreach (Animator a in anims)
                if (a && a.gameObject.activeInHierarchy && a.enabled && a.name.IndexOf("V21", StringComparison.OrdinalIgnoreCase) >= 0) { visualAnimator = a; return; }
            foreach (Animator a in anims)
                if (a && a.gameObject.activeInHierarchy && a.enabled) { visualAnimator = a; return; }
        }
        private AudioSource EnsureAudioSource(string name, bool loop)
        {
            Transform existing = transform.Find(name);
            GameObject target;
            if (existing) target = existing.gameObject;
            else { target = new GameObject(name); target.transform.SetParent(transform, false); }
            AudioSource source = target.GetComponent<AudioSource>();
            if (!source) source = target.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Max(0.1f, minAudibleDistance);
            source.maxDistance = Mathf.Max(source.minDistance + 1f, maxAudibleDistance);
            source.volume = characterVolume;
            return source;
        }
        private void Update()
        {
            if (!movementRoot) movementRoot = transform;
            if (!visualAnimator || !visualAnimator.enabled || !visualAnimator.gameObject.activeInHierarchy) ResolveAnimator();
            float dt = Mathf.Max(Time.deltaTime, .001f);
            Vector3 pos = movementRoot.position;
            if (!hasPrevious)
            {
                hasPrevious = true;
                previousPosition = pos;
                // Do not make a noise on spawn / enable.
                return;
            }
            Vector3 diff = pos - previousPosition;
            previousPosition = pos;
            float horizontal = new Vector2(diff.x, diff.z).magnitude;
            float verticalSpeed = diff.y / dt;
            bool teleported = horizontal > 1.5f || Mathf.Abs(diff.y) > 1.1f;
            float rawSpeed = teleported ? 0f : horizontal / dt;
            float speed = teleported ? 0f : Mathf.Min(12f, rawSpeed);
            filteredSpeed = Mathf.Lerp(filteredSpeed, speed, 1f - Mathf.Exp(-8f * dt));
            string clipName = ReadClipName();
            currentClipName = clipName;
            string lower = clipName.ToLowerInvariant();
            bool animationRun = ContainsAny(lower, "run", "corr", "sprint");
            bool animationWalk = ContainsAny(lower, "walk", "andar", "caminh");
            running = (animationRun && filteredSpeed > .35f) || (!animationWalk && filteredSpeed > 2.0f);
            searching = ContainsAny(lower, "search", "pesquisar", "invest", "inspect", "procur");

            // Dispatch jump BEFORE checking for steps; same frame jump begins, steps stop.
            string action = RecognizeAction(lower);
            if (action != previousAction)
            {
                if (!string.IsNullOrEmpty(action)) DispatchAction(action);
                previousAction = action;
            }

            bool grounded = !teleported && ProbeGrounded(pos, verticalSpeed, lower);
            IsGrounded = grounded;

            // One landing sound only after a real airborne interval and a measured descent.
            // The actual ground transition is independent of input keys / animation playback.
            // Displacements classified as teleportations never create fake landings.
            if (teleported)
            {
                ResetAirTracking();
            }
            else if (!grounded)
            {
                if (!trackingAir)
                {
                    trackingAir = true;
                    secondsInAir = 0f;
                    highestAirY = pos.y;
                    fastestDescent = 0f;
                }
                secondsInAir += dt;
                highestAirY = Mathf.Max(highestAirY, pos.y);
                fastestDescent = Mathf.Max(fastestDescent, -verticalSpeed);
            }
            else if (trackingAir)
            {
                float drop = Mathf.Max(0f, highestAirY - pos.y);
                bool realFall = secondsInAir >= minAirTimeForLanding &&
                    (drop >= minLandingDrop || fastestDescent >= minLandingDownSpeed);
                if (automaticLandingSound && realFall)
                    PlayLandingImpact(drop, fastestDescent);
                ResetAirTracking();
            }

            if (!grounded)
            {
                // No accumulated distance and no residual footstep sound during jumps.
                CutOffSteps();
            }
            else
            {
                if (!wasGrounded)
                {
                    distanceSinceStep = 0f;
                    noStepsBefore = Mathf.Max(noStepsBefore, Time.time + landingStepDelay);
                }
                if (enableSteps && rawSpeed > .18f && horizontal > .0001f && Time.time >= noStepsBefore)
                {
                    // Require BOTH physical distance AND elapsed time. Prevents cadence
                    // acceleration at higher frame rates or when holding W in a jump.
                    float meters = actorKind == ActorKind.Maria
                        ? (running ? mariaRunDistance : mariaWalkDistance)
                        : (running ? scoobyRunDistance : scoobyWalkDistance);
                    float seconds = actorKind == ActorKind.Maria
                        ? (running ? mariaRunMinInterval : mariaWalkMinInterval)
                        : (running ? scoobyRunMinInterval : scoobyWalkMinInterval);
                    float stride = Mathf.Max(.20f, meters);
                    distanceSinceStep = Mathf.Min(stride, distanceSinceStep + horizontal);
                    if (distanceSinceStep >= stride && Time.time - lastStepTime >= seconds)
                    {
                        AudioClip clip = Choose(running ? runSteps : walkSteps);
                        // A long audio file is not allowed to overlap the next footstep.
                        if (clip && stepSource && !stepSource.isPlaying)
                        {
                            // +15% by default only while running (0.80 -> 0.92).
                            PlayStep(clip, running ? Mathf.Clamp01(.80f * runFootstepGain) : .52f);
                            lastStepTime = Time.time;
                            distanceSinceStep = 0f;
                        }
                    }
                }
                else if (teleported || rawSpeed < .08f) distanceSinceStep = 0f;
            }
            wasGrounded = grounded;

            if (enableOccasionalVoices && Time.time >= nextVoiceTime)
            {
                if (actorKind == ActorKind.Maria && filteredSpeed < 1.1f) PlayVoice();
                else if (actorKind == ActorKind.Scooby && filteredSpeed < .75f)
                {
                    if (UnityEngine.Random.value > .50f) PlayGrowl(); else PlaySound(dogWhine, .32f);
                }
                nextVoiceTime = Time.time + UnityEngine.Random.Range(18f, 34f);
            }
            if (fallbackToLegacyPlayerKeys && actorKind == ActorKind.Scooby && !legacyInputUnavailable) ReadLegacyKeys();
        }

        // Gravity/contact check independent of W/A/S/D keys or horizontal velocity.
        // Uses only a few nonallocating downward rays and ignores this actor's colliders.
        private bool ProbeGrounded(Vector3 rootPos, float verticalSpeed, string clipLower)
        {
            if (ContainsAny(clipLower, "jump", "pular", "salto", "fall", "airborne", "hang", "pendur")) return false;
            if (Time.time < noStepsBefore && verticalSpeed > .15f) return false;
            if (verticalSpeed > .18f) return false;
            if (Time.time - gameplayGroundedStamp <= .20f) return gameplayGroundedValue;
            if (!requireGroundContact) return true; // Only for diagnosing floors without Colliders.

            CacheGroundSources();
            // Moving down without ground contact is falling, not walking.
            if (verticalSpeed < -.22f && (!cachedController || !cachedController.isGrounded)) return false;
            float footY = rootPos.y;
            if (cachedBodyCollider && cachedBodyCollider.enabled && cachedBodyCollider.gameObject.activeInHierarchy)
                footY = cachedBodyCollider.bounds.min.y;
            else if (cachedFootRenderer && cachedFootRenderer.enabled)
                footY = cachedFootRenderer.bounds.min.y;

            const float startAboveFeet = .20f;
            float rayLength = startAboveFeet + Mathf.Clamp(footGroundTolerance, .06f, .30f);
            float centerX = rootPos.x;
            float centerZ = rootPos.z;
            bool rayContact = GroundRay(new Vector3(centerX, footY + startAboveFeet, centerZ), rayLength);
            // Small additional probes at either side handle foot contact near a step edge.
            if (!rayContact && cachedBodyCollider)
            {
                float spread = Mathf.Min(.14f, Mathf.Min(cachedBodyCollider.bounds.extents.x, cachedBodyCollider.bounds.extents.z) * .5f);
                if (spread > .035f)
                {
                    rayContact = GroundRay(new Vector3(centerX + spread, footY + startAboveFeet, centerZ), rayLength)
                        || GroundRay(new Vector3(centerX - spread, footY + startAboveFeet, centerZ), rayLength);
                }
            }
            // An active CharacterController may know about a moving platform that a
            // ray misses. Do not use a controller that says grounded during upward motion.
            if (!rayContact && cachedController && cachedController.enabled && cachedController.isGrounded && verticalSpeed <= .04f)
                rayContact = true;
            return rayContact;
        }

        private void ResetAirTracking()
        {
            trackingAir = false;
            secondsInAir = 0f;
            highestAirY = 0f;
            fastestDescent = 0f;
        }

        // Reuses V23's real Scooby landing clip. Maria can have a dedicated land clip
        // or safely falls back to a pre-existing footstep Foley (not a synthetic beep).
        private void PlayLandingImpact(float dropMeters, float downSpeed)
        {
            if (Time.time - lastLandingSoundTime < landingSoundCooldown) return;
            AudioClip clip = actorKind == ActorKind.Scooby
                ? scoobyLand : (mariaLand ? mariaLand : Choose(walkSteps));
            if (!clip || !isActiveAndEnabled) return;

            float severity = Mathf.Max(dropMeters, downSpeed * .15f);
            float normalized = Mathf.InverseLerp(.16f, 1.50f, severity);
            float volume = Mathf.Clamp01(landingBaseVolume * Mathf.Lerp(.83f, 1.16f, normalized));

            lastLandingSoundTime = Time.time;
            noStepsBefore = Mathf.Max(noStepsBefore, Time.time + landingStepDelay);
            CutOffSteps();
            if (landingSource)
            {
                landingSource.pitch = UnityEngine.Random.Range(.89f, .97f);
                landingSource.PlayOneShot(clip, volume);
            }
            else PlaySound(clip, volume);
        }

        private void CacheGroundSources()
        {
            if (groundSourcesCached) return;
            groundSourcesCached = true;
            if (!movementRoot) return;
            cachedController = movementRoot.GetComponent<CharacterController>();
            if (!cachedController) cachedController = movementRoot.GetComponentInChildren<CharacterController>(true);
            if (cachedController && cachedController.enabled && !cachedController.isTrigger)
            {
                cachedBodyCollider = cachedController;
                return;
            }
            // Prefer a gameplay capsule collider on actor root (not a tiny body part).
            Collider[] candidates = movementRoot.GetComponentsInChildren<Collider>(true);
            float scoreMax = -1f;
            foreach (Collider c in candidates)
            {
                if (!c || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                Bounds b = c.bounds;
                float score = b.size.y + (c.transform == movementRoot ? 100f : 0f);
                if (score > scoreMax && b.size.y > .18f)
                {
                    cachedBodyCollider = c;
                    scoreMax = score;
                }
            }
            if (cachedBodyCollider) return;
            // Only when a character has no physical collider: use the feet of
            // the visible mesh as an estimate, never the camera or a marker.
            foreach (Renderer r in movementRoot.GetComponentsInChildren<Renderer>(false))
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.bounds.size.y < .12f) continue;
                if (!cachedFootRenderer || r.bounds.min.y < cachedFootRenderer.bounds.min.y)
                    cachedFootRenderer = r;
            }
        }

        private bool GroundRay(Vector3 origin, float maxDistance)
        {
            int hits = Physics.RaycastNonAlloc(origin, Vector3.down, groundRayHits,
                maxDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; ++i)
            {
                Collider c = groundRayHits[i].collider;
                if (!c || c.transform.IsChildOf(transform)) continue; // Never hit own body.
                if (groundRayHits[i].normal.y < .53f) continue; // Walls are not floor.
                return true;
            }
            return false;
        }

        private string ReadClipName()
        {
            if (!visualAnimator || !visualAnimator.enabled || !visualAnimator.gameObject.activeInHierarchy || !visualAnimator.isActiveAndEnabled) return "";
            if (!visualAnimator.runtimeAnimatorController || visualAnimator.layerCount <= 0) return "";
            AnimatorClipInfo[] clips = visualAnimator.GetCurrentAnimatorClipInfo(0);
            if (clips != null && clips.Length > 0 && clips[0].clip != null) return clips[0].clip.name;
            return "";
        }
        private static bool ContainsAny(string value, params string[] patterns)
        {
            foreach (string p in patterns)
                if (value.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
        private string RecognizeAction(string c)
        {
            if (string.IsNullOrEmpty(c)) return "";
            if (ContainsAny(c, "alert", "alerta")) return "alert";
            if (ContainsAny(c, "search", "pesquisar", "inspect", "invest")) return "search";
            if (ContainsAny(c, "catch", "captur")) return "catch";
            if (ContainsAny(c, "bite", "morder", "mordida")) return "bite";
            if (ContainsAny(c, "hang", "pendur")) return "hang";
            if (ContainsAny(c, "bark", "latir")) return "bark";
            if (ContainsAny(c, "growl", "grunh")) return "growl";
            if (ContainsAny(c, "jump", "pular", "salto")) return "jump";
            if (ContainsAny(c, "crouchenter", "crouch", "agachar", "agach")) return "crouch";
            if (ContainsAny(c, "sniff", "farej")) return "sniff";
            return "";
        }
        private void DispatchAction(string type)
        {
            switch (type)
            {
                case "alert": ActionAlert(); break;
                case "search": ActionSearch(); break;
                case "catch": ActionCatch(); break;
                case "bite": ActionBite(); break;
                case "hang": ActionHang(); break;
                case "bark": ActionBark(); break;
                case "growl": PlayGrowl(); break;
                case "jump": ActionJump(); break;
                case "crouch": ActionCrouch(); break;
                case "sniff": if (actorKind == ActorKind.Scooby) PlaySound(dogSniff, .5f); break;
            }
        }
        private AudioClip Choose(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            variation = (variation + 1) % clips.Length;
            return clips[variation];
        }
        private void PlaySound(AudioClip clip, float vol)
        {
            if (clip && actionSource && isActiveAndEnabled)
            {
                actionSource.pitch = UnityEngine.Random.Range(.96f, 1.04f);
                actionSource.PlayOneShot(clip, Mathf.Clamp01(vol));
            }
        }
        private void PlayStep(AudioClip clip, float vol)
        {
            if (clip && stepSource && isActiveAndEnabled)
            {
                stepSource.pitch = UnityEngine.Random.Range(.94f, 1.06f);
                stepSource.PlayOneShot(clip, Mathf.Clamp01(vol));
            }
        }
        // PUBLIC HOOKS: callable from Animation Events or existing gameplay scripts.
        public void ActionJump()
        {
            if (Time.time - lastJumpTime < .18f) return;
            lastJumpTime = Time.time;
            noStepsBefore = Mathf.Max(noStepsBefore, Time.time + .24f);
            IsGrounded = false;
            wasGrounded = false;
            CutOffSteps();
            PlaySound(actorKind == ActorKind.Scooby ? scoobyJump : mariaJump, .76f);
        }
        // Compatible with animation events / gameplay hooks, but physical landing
        // is handled automatically above. Shared cooldown avoids double playback.
        public void ActionLand()
        {
            if (hasPrevious && !IsGrounded) return;
            PlayLandingImpact(0.25f, 1.4f);
        }
        public void ActionCrouch() { PlaySound(actorKind == ActorKind.Scooby ? scoobyCrouch : mariaCrouch, .65f); }
        public void ActionBite() { if (actorKind == ActorKind.Scooby && Time.time - lastBiteTime >= .16f) { lastBiteTime = Time.time; PlaySound(biteSound, .90f); } }
        public void ActionHang() { if (actorKind == ActorKind.Scooby) PlaySound(hangSound, .69f); }
        public void ActionBark() { if (actorKind == ActorKind.Scooby && Time.time - lastBarkTime > .55f) { lastBarkTime = Time.time; PlaySound(Choose(dogBarks), .9f); } }
        public void PlayGrowl() { if (actorKind == ActorKind.Scooby) PlaySound(Choose(dogGrowls), .58f); }
        public void ActionSniff() { if (actorKind == ActorKind.Scooby) PlaySound(dogSniff, .55f); else PlaySound(searchSound, .40f); }
        public void ActionPant() { if (actorKind == ActorKind.Scooby) PlaySound(dogPant, .32f); }
        public void ActionAlert()
        {
            if (actorKind != ActorKind.Maria || Time.time - lastAlertTime < .6f) return;
            lastAlertTime = Time.time;
            PlaySound(alertSound, .70f);
            if (UnityEngine.Random.value > .43f) PlayVoice();
        }
        public void ActionSearch()
        {
            if (actorKind != ActorKind.Maria || Time.time - lastSearchTime < 2f) return;
            lastSearchTime = Time.time;
            PlaySound(searchSound, .50f);
            if (UnityEngine.Random.value > .52f) PlayVoice();
        }
        public void ActionCatch() { if (actorKind == ActorKind.Maria) PlaySound(catchSound, .80f); }
        public void PlayVoice() { if (actorKind == ActorKind.Maria) PlaySound(Choose(childVoices), .56f); }
        public void PlayGiggle() { if (actorKind == ActorKind.Maria) PlaySound(childGiggle, .45f); }

        // Legacy keys: optional fallback only; works with the old Input Manager/Both.
        // C/Ctrl and G are known from the existing gameplay. Actions should preferably call hooks directly.
        private void ReadLegacyKeys()
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.G)) ActionBite();
                if (Input.GetKeyDown(KeyCode.Space)) ActionJump();
                if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)) ActionCrouch();
            }
            catch (InvalidOperationException) { legacyInputUnavailable = true; }
        }
    }
}
