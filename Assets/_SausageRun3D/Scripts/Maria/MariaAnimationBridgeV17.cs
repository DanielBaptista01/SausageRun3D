using UnityEngine;

namespace SausageRun3D.MariaIntegration
{
    /// <summary>
    /// Controla SOMENTE o Animator visual da Maria. Nunca altera movimento, IA, colisor ou camera.
    /// A IA pode chamar os metodos publicos para ativar as animacoes especiais.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MariaAnimationBridgeV17 : MonoBehaviour
    {
        public Animator visualAnimator;
        public Transform movementReference;
        public bool automaticLocomotion = true;
        [Min(0.01f)] public float velocitySmoothing = 10f;
        [Min(0f)] public float maximumSpeed = 8f;

        private Vector3 lastPosition;
        private float filteredSpeed;
        private bool initialized;

        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int AlertHash = Animator.StringToHash("Alert");
        private static readonly int SearchHash = Animator.StringToHash("Search");
        private static readonly int StopSearchHash = Animator.StringToHash("StopSearch");
        private static readonly int CatchHash = Animator.StringToHash("Catch");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int TurnHash = Animator.StringToHash("Turn");
        private static readonly int CrouchHash = Animator.StringToHash("Crouch");
        private static readonly int StandHash = Animator.StringToHash("Stand");

        private void Awake()
        {
            if (movementReference == null) movementReference = transform;
            if (visualAnimator == null) visualAnimator = GetComponentInChildren<Animator>(true);
            if (visualAnimator != null) visualAnimator.applyRootMotion = false;
            ResetSpeedSampling();
        }

        private void OnEnable()
        {
            ResetSpeedSampling();
        }

        private void ResetSpeedSampling()
        {
            var source = movementReference != null ? movementReference : transform;
            lastPosition = source.position;
            filteredSpeed = 0f;
            initialized = true;
        }

        private void Update()
        {
            if (!automaticLocomotion || visualAnimator == null) return;
            Transform source = movementReference != null ? movementReference : transform;
            if (!initialized) ResetSpeedSampling();
            Vector3 delta = source.position - lastPosition;
            lastPosition = source.position;
            delta.y = 0f;
            if (Time.deltaTime <= 0.00001f) return;
            float speed = Mathf.Min(maximumSpeed, delta.magnitude / Time.deltaTime);
            float smoothing = 1f - Mathf.Exp(-velocitySmoothing * Time.deltaTime);
            filteredSpeed = Mathf.Lerp(filteredSpeed, speed, smoothing);
            visualAnimator.SetFloat(Speed, filteredSpeed);
        }

        public void SetManualSpeed(float speed)
        {
            if (visualAnimator == null) return;
            automaticLocomotion = false;
            visualAnimator.SetFloat(Speed, Mathf.Max(0f, speed));
        }

        public void UseAutomaticSpeed()
        {
            automaticLocomotion = true;
            ResetSpeedSampling();
        }

        private void Trigger(int parameter)
        {
            if (visualAnimator != null) visualAnimator.SetTrigger(parameter);
        }

        public void ReactToAlert() { Trigger(AlertHash); }
        public void BeginSearching() { Trigger(SearchHash); }
        public void StopSearching() { Trigger(StopSearchHash); }
        public void CatchScooby() { Trigger(CatchHash); }
        public void Jump() { Trigger(JumpHash); }
        public void Turn() { Trigger(TurnHash); }
        public void Crouch() { Trigger(CrouchHash); }
        public void Stand() { Trigger(StandHash); }
    }
}
