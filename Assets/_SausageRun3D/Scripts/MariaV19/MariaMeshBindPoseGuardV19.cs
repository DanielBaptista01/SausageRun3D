using UnityEngine;

namespace SausageRun3D.MariaIntegration
{
    /// <summary>
    /// Protege a transformacao de IMPORTACAO da malha, que nao e uma articulacao
    /// do rig. Nao altera vertices, osso Root, AnimatorController ou MariaAI.
    /// Nao se executa em Edit Mode; registra somente valores previamente
    /// aferidos pelo editor a partir do prefab FBX.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(32000)]
    public sealed class MariaMeshBindPoseGuardV19 : MonoBehaviour
    {
        [SerializeField] private Vector3 restLocalPosition = Vector3.zero;
        [SerializeField] private Quaternion restLocalRotation = Quaternion.identity;
        [SerializeField] private Vector3 restLocalScale = Vector3.one;
        [SerializeField] private SkinnedMeshRenderer targetRenderer;
        [SerializeField] private bool restorePosition = false;
        [SerializeField] private bool restoreRotation = true;
        [SerializeField] private bool restoreScale = true;
        [SerializeField] private bool keepSkinningUpdated = true;

        public void Configure(Vector3 position, Quaternion rotation, Vector3 scale,
            SkinnedMeshRenderer renderer)
        {
            restLocalPosition = position;
            restLocalRotation = rotation;
            restLocalScale = scale;
            targetRenderer = renderer;
        }

        public Vector3 ConfiguredScale { get { return restLocalScale; } }
        public Quaternion ConfiguredRotation { get { return restLocalRotation; } }

        private void Awake()
        {
            if (Application.isPlaying && keepSkinningUpdated && targetRenderer)
                targetRenderer.updateWhenOffscreen = true;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            // Restaurar SOMENTE o transform do Renderer, APOS a avaliacao do Animator.
            // Ossos e deformacoes internas continuam sob controle do Animator.
            if (restorePosition) transform.localPosition = restLocalPosition;
            if (restoreRotation) transform.localRotation = restLocalRotation;
            if (restoreScale) transform.localScale = restLocalScale;
            if (keepSkinningUpdated && targetRenderer && !targetRenderer.updateWhenOffscreen)
                targetRenderer.updateWhenOffscreen = true;
        }
    }
}
