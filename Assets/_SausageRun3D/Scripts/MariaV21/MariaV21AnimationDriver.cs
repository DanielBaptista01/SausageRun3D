using UnityEngine;

namespace SausageRun3D.MariaV21
{
    /// <summary>
    /// Only controls the V21 visual Animator. Does not move Maria, change colliders,
    /// or replace MariaAI. Special actions must be called by the AI explicitly.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MariaV21AnimationDriver : MonoBehaviour
    {
        [SerializeField] private Animator visualAnimator;
        [SerializeField] private Transform mariaMovementRoot;
        [SerializeField] private float runThresholdMetersPerSecond = 1.5f;
        [SerializeField] private bool automaticLocomotion = true;
        private Vector3 previous;
        private float filteredSpeed;
        private bool initialized;

        public void SetReferences(Animator animator, Transform movementRoot)
        {
            visualAnimator = animator;
            mariaMovementRoot = movementRoot;
            initialized = false;
        }

        private void OnEnable() { initialized = false; }

        private void Update()
        {
            if (!automaticLocomotion || !visualAnimator || !visualAnimator.enabled) return;
            if (!mariaMovementRoot && transform.parent) mariaMovementRoot = transform.parent;
            if (!mariaMovementRoot) return;
            Vector3 now = mariaMovementRoot.position;
            if (!initialized) { previous = now; initialized = true; return; }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 delta = now - previous;
            delta.y = 0f;
            previous = now;
            float speed = Mathf.Clamp(delta.magnitude / dt, 0f, 10f);
            filteredSpeed = Mathf.Lerp(filteredSpeed, speed, 1f - Mathf.Exp(-9f * dt));
            visualAnimator.SetFloat("Speed", filteredSpeed);
        }

        public void PlayAction(string stateName)
        {
            if (!visualAnimator || !visualAnimator.enabled || string.IsNullOrEmpty(stateName)) return;
            visualAnimator.CrossFadeInFixedTime(stateName, 0.12f, 0, 0f);
        }
        public void Search() { PlayAction("Search"); }
        public void Alert() { PlayAction("Alert"); }
        public void Catch() { PlayAction("Catch"); }
        public void Jump() { PlayAction("Jump"); }
        public void Turn() { PlayAction("Turn"); }
        public void CrouchEnter() { PlayAction("CrouchEnter"); }
        public void CrouchHold() { PlayAction("CrouchHold"); }
        public void CrouchExit() { PlayAction("CrouchExit"); }
        public void ReturnToLocomotion() { PlayAction("Idle"); }
        public void UseAutomaticSpeed() { automaticLocomotion = true; initialized = false; }
        public void UseManualSpeed(float metersPerSecond)
        {
            automaticLocomotion = false;
            if (visualAnimator) visualAnimator.SetFloat("Speed", Mathf.Max(0f, metersPerSecond));
        }
        public float RunThreshold { get { return runThresholdMetersPerSecond; } }
    }
}
