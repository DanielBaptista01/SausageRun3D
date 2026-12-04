using UnityEngine;

namespace SausageRun3D.Scooby
{
    /// <summary>
    /// Visuais de primeira pessoa independentes do SkinnedMeshRenderer do corpo.
    /// Nao modifica movimento, fisica ou input: apenas acompanha o angulo existente.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public sealed class ScoobyFirstPersonNatural : MonoBehaviour
    {
        [Header("Referencias (preenchidas pela etapa 43)")]
        public Transform playerRoot;
        public Transform headBone;
        public Transform snoutView;
        public Transform pawsView;

        [Header("Primeira pessoa")]
        public bool showSnout = true;
        public bool showPawsWhenLookingDown = true;
        [Range(-15f, 30f)] public float neutralPitch = 6f;
        [Range(0f, 65f)] public float pawsStartPitch = 18f;
        [Range(15f, 85f)] public float pawsFullPitch = 56f;
        [Range(1f, 30f)] public float pawsSmoothSpeed = 9f;
        [Range(0f, 0.03f)] public float subtleWalkingBob = 0.007f;

        [Header("Cabeca acompanha o olhar - opcional")]
        public bool rotateHeadBone = true;
        [Range(0f, 1f)] public float headFollowStrength = 0.55f;
        [Range(0f, 50f)] public float maxHeadPitch = 28f;

        // Backup para reversao na etapa 43.
        [HideInInspector] public GameObject[] originalLayerObjects;
        [HideInInspector] public int[] originalLayers;
        [HideInInspector] public int originalCullingMask;
        [HideInInspector] public bool backupCaptured;
        [HideInInspector] public Behaviour eyeViewSettingsComponent;
        [HideInInspector] public bool eyeViewSettingsEnabled;

        private float pawAmount;
        private Quaternion lastHeadApplied;
        private Quaternion lastHeadBase;
        private bool hasHeadApplied;
        private Vector3 previousPlayerPosition;
        private float movementAmount;
        private Vector3 pawBasePosition;
        private Vector3 snoutBasePosition;
        private bool positionsRecorded;

        private void OnEnable()
        {
            positionsRecorded = false;
            hasHeadApplied = false;
            if (playerRoot != null) previousPlayerPosition = playerRoot.position;
        }

        private void LateUpdate()
        {
            if (snoutView == null && pawsView == null && headBone == null) return;
            if (!positionsRecorded)
            {
                if (pawsView != null) pawBasePosition = pawsView.localPosition;
                if (snoutView != null) snoutBasePosition = snoutView.localPosition;
                positionsRecorded = true;
            }

            float currentPitch = Mathf.DeltaAngle(0f, transform.localEulerAngles.x);
            float downwardAngle = Mathf.DeltaAngle(neutralPitch, currentPitch);

            float target = 0f;
            if (showPawsWhenLookingDown)
                target = Mathf.InverseLerp(pawsStartPitch, Mathf.Max(pawsStartPitch + 1f, pawsFullPitch), downwardAngle);

            float lerp = Application.isPlaying ? 1f - Mathf.Exp(-pawsSmoothSpeed * Time.deltaTime) : 1f;
            pawAmount = Mathf.Lerp(pawAmount, target, lerp);
            if (pawsView != null)
            {
                pawsView.gameObject.SetActive(showPawsWhenLookingDown && pawAmount > 0.005f);
                pawsView.localScale = Vector3.one * Mathf.Max(0.001f, pawAmount);
            }
            if (snoutView != null) snoutView.gameObject.SetActive(showSnout);

            // Movimento visual sutil; nao aplica deslocamento ao jogador nem ao Animator.
            if (Application.isPlaying && playerRoot != null && Time.deltaTime > 0f)
            {
                Vector3 movement = playerRoot.position - previousPlayerPosition;
                movement.y = 0f;
                float speed = movement.magnitude / Mathf.Max(0.001f, Time.deltaTime);
                float targetMove = Mathf.Clamp01(speed / 1.2f);
                movementAmount = Mathf.Lerp(movementAmount, targetMove, lerp);
                previousPlayerPosition = playerRoot.position;
            }
            else if (!Application.isPlaying) movementAmount = 0f;

            float bob = Mathf.Sin(Time.time * 12f) * subtleWalkingBob * movementAmount;
            if (snoutView != null) snoutView.localPosition = snoutBasePosition + Vector3.up * bob;
            if (pawsView != null) pawsView.localPosition = pawBasePosition + Vector3.up * (bob * 0.5f);

            UpdateHeadBone(downwardAngle);
        }

        private void UpdateHeadBone(float pitchDelta)
        {
            if (!rotateHeadBone || headBone == null || playerRoot == null)
            {
                ResetHeadIfNeeded();
                return;
            }

            // A animacao do rig pode ter atualizado o osso neste frame.
            // Se nao atualizou, removemos implicitamente o nosso ultimo offset
            // reutilizando a pose base, para nao acumular rotacoes.
            Quaternion observed = headBone.rotation;
            Quaternion baseRotation = hasHeadApplied && Quaternion.Angle(observed, lastHeadApplied) < 0.1f
                ? lastHeadBase
                : observed;
            float degrees = Mathf.Clamp(pitchDelta * headFollowStrength, -maxHeadPitch, maxHeadPitch);
            Quaternion result = Quaternion.AngleAxis(degrees, playerRoot.right) * baseRotation;
            headBone.rotation = result;
            lastHeadBase = baseRotation;
            lastHeadApplied = result;
            hasHeadApplied = true;
        }

        private void ResetHeadIfNeeded()
        {
            if (headBone == null || !hasHeadApplied) return;
            if (Quaternion.Angle(headBone.rotation, lastHeadApplied) < 0.1f)
                headBone.rotation = lastHeadBase;
            hasHeadApplied = false;
        }

        private void OnDisable()
        {
            ResetHeadIfNeeded();
        }
    }
}
