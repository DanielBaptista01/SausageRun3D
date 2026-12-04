using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.AudioV23
{
    // Plays when a collectible actually disappears / gets attached to the player nearby;
    // never from mere proximity alone. For guaranteed correctness call director methods
    // at confirmed collection points in BiscoitoColetavel / BolinhaColetavel.
    [DisallowMultipleComponent]
    public sealed class SRCollectibleAudioWatchV237 : MonoBehaviour
    {
        public enum Kind { Cookie, Ball }
        public Kind kind;
        public SRGameplayAudioDirectorV237 audioDirector;
        public Transform scooby;
        [Range(.6f, 5f)] public float requiredPlayerDistance = 2.4f;
        public bool detectDisableOrDestroy = true;
        public bool detectAttachToPlayer = true;
        private Transform initialParent;
        private bool fired;
        private bool quitting;
        private float createdAt;
        private void Awake()
        {
            initialParent = transform.parent;
            createdAt = Time.time;
            if (!audioDirector) audioDirector = FindFirstObjectByType<SRGameplayAudioDirectorV237>();
            if (!scooby && audioDirector) scooby = audioDirector.scooby;
        }
        private bool CanFire()
        {
            return !fired && !quitting && Application.isPlaying && Time.time - createdAt > .35f &&
                gameObject.scene.IsValid() && SceneManager.GetActiveScene() == gameObject.scene &&
                audioDirector && scooby && Vector3.Distance(transform.position, scooby.position) < requiredPlayerDistance;
        }
        private void Fire()
        {
            if (!CanFire()) return;
            fired = true;
            if (kind == Kind.Cookie) audioDirector.OnCookieCollected();
            else audioDirector.OnBallPickedUp();
        }
        private void Update()
        {
            if (detectAttachToPlayer && !fired && transform.parent != initialParent && scooby &&
                (transform.parent == scooby || (transform.parent && transform.parent.IsChildOf(scooby)))) Fire();
        }
        private void OnDisable() { if (detectDisableOrDestroy) Fire(); }
        private void OnDestroy() { if (detectDisableOrDestroy) Fire(); }
        private void OnApplicationQuit() { quitting = true; }
    }

    // Optional scene observer. Confirmed game-state events take precedence over heuristics.
    [DisallowMultipleComponent]
    public sealed class SRMariaCatchAudioWatchV237 : MonoBehaviour
    {
        public SRGameplayAudioDirectorV237 audioDirector;
        public SRCharacterAudioV23 mariaAudio;
        public Transform scooby;
        [Range(.65f, 2.8f)] public float contactDistance = 1.35f;
        public bool useCatchAnimationAndDistance = true;
        private bool wasCatching;
        private void Awake()
        {
            if (!audioDirector) audioDirector = FindFirstObjectByType<SRGameplayAudioDirectorV237>();
            if (!mariaAudio) mariaAudio = GetComponentInChildren<SRCharacterAudioV23>(true);
            if (!scooby && audioDirector) scooby = audioDirector.scooby;
        }
        private void Update()
        {
            if (!useCatchAnimationAndDistance || !audioDirector || !scooby || !mariaAudio) return;
            string anim = mariaAudio.CurrentAnimation ?? "";
            bool catching = anim.IndexOf("Catch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            anim.IndexOf("Captur", StringComparison.OrdinalIgnoreCase) >= 0;
            if (catching && !wasCatching && Vector3.Distance(transform.position, scooby.position) <= contactDistance)
                audioDirector.OnCaughtByMaria();
            wasCatching = catching;
        }
    }

    [DisallowMultipleComponent]
    public sealed class SRScoobyEffortAudioWatchV237 : MonoBehaviour
    {
        public SRGameplayAudioDirectorV237 audioDirector;
        public SRCharacterAudioV23 existingAudio;
        public Transform movementRoot;
        [Range(.03f, 1f)] public float hangingMoveMinSpeed = .17f;
        private Vector3 prev;
        private bool hasPrev;
        private bool wasJumping;
        private bool wasHanging;
        private void Awake()
        {
            if (!audioDirector) audioDirector = FindFirstObjectByType<SRGameplayAudioDirectorV237>();
            if (!existingAudio) existingAudio = GetComponentInChildren<SRCharacterAudioV23>(true);
            if (!movementRoot) movementRoot = transform;
        }
        private void Update()
        {
            if (!audioDirector || !movementRoot || !existingAudio) return;
            string animation = (existingAudio.CurrentAnimation ?? "").ToLowerInvariant();
            bool jump = animation.Contains("jump") || animation.Contains("pular") || animation.Contains("salto");
            bool hang = animation.Contains("hang") || animation.Contains("pendur") || animation.Contains("climb") || animation.Contains("escalad");
            if (jump && !wasJumping) audioDirector.OnJumpEffort();
            float speed = 0f;
            if (hasPrev && Time.deltaTime > 0.0001f)
            { Vector3 v = movementRoot.position - prev; v.y = 0f; speed = v.magnitude / Time.deltaTime; }
            hasPrev = true; prev = movementRoot.position;
            if (hang && speed > hangingMoveMinSpeed) audioDirector.OnHangingMoveEffort();
            if (!hang && wasHanging) audioDirector.OnHangingEnded();
            wasJumping = jump; wasHanging = hang;
        }
        public void NotifyJumpStarted() { if (audioDirector) audioDirector.OnJumpEffort(); }
        public void NotifyHangingMove() { if (audioDirector) audioDirector.OnHangingMoveEffort(); }
        public void NotifyHangingStopped() { if (audioDirector) audioDirector.OnHangingEnded(); }
    }

    // Victory only when gameplay reports success, OR if a known Boolean success field
    // in CasinhaScoobyObjetivo changes false -> true. Does not celebrate proximity alone.
    [DisallowMultipleComponent]
    public sealed class SRGoalAudioWatchV237 : MonoBehaviour
    {
        public SRGameplayAudioDirectorV237 audioDirector;
        public MonoBehaviour goalScript;
        private bool previousSuccess;
        private bool initialized;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Names = { "vitoria", "venceu", "vencedor", "concluido", "concluiu",
            "objetivoConcluido", "objetivoCompleto", "jogoVencido", "gameWon", "hasWon", "isComplete" };
        private void Awake()
        {
            if (!audioDirector) audioDirector = FindFirstObjectByType<SRGameplayAudioDirectorV237>();
            if (!goalScript)
            {
                foreach (MonoBehaviour m in GetComponents<MonoBehaviour>())
                    if (m && m.GetType().Name == "CasinhaScoobyObjetivo") { goalScript = m; break; }
            }
        }
        private bool TryReadSuccess(out bool success)
        {
            success = false;
            if (!goalScript) return false;
            Type type = goalScript.GetType();
            foreach (string name in Names)
            {
                FieldInfo field = type.GetField(name, Flags);
                if (field != null && field.FieldType == typeof(bool))
                { try { success = (bool)field.GetValue(goalScript); return true; } catch { } }
                PropertyInfo property = type.GetProperty(name, Flags);
                if (property != null && property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0)
                { try { success = (bool)property.GetValue(goalScript, null); return true; } catch { } }
            }
            return false;
        }
        private void Update()
        {
            bool now;
            if (!audioDirector || !TryReadSuccess(out now)) return;
            if (initialized && now && !previousSuccess) audioDirector.OnBallDeliveredToHouse();
            initialized = true; previousSuccess = now;
        }
        public void NotifyGoalCompleted() { if (audioDirector) audioDirector.OnBallDeliveredToHouse(); }
    }
}
