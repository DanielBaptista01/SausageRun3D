using UnityEngine;

namespace SausageRun3D.MariaIntegration
{
    /// <summary>
    /// Mantem apenas o ROOT VISUAL no transform local definido no Editor.
    /// Nao altera o Transform da MariaAI, dos ossos, nem a posicao global da IA.
    /// Atua apos o Animator (Normal update) como protecao secundaria.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(31000)]
    public sealed class MariaVisualRootLockV18 : MonoBehaviour
    {
        [SerializeField] private Vector3 localPosition = Vector3.zero;
        [SerializeField] private Quaternion localRotation = Quaternion.identity;
        [SerializeField] private Vector3 localScale = Vector3.one;
        [SerializeField] private bool lockPosition = true;
        [SerializeField] private bool lockRotation = true;
        [SerializeField] private bool lockScale = true;

        /// <summary>Invocado pelo instalador EM EDIT MODE antes do Play.</summary>
        public void ConfigureFromCurrentTransform()
        {
            localPosition = transform.localPosition;
            localRotation = transform.localRotation;
            localScale = transform.localScale;
        }

        private void LateUpdate()
        {
            if (lockPosition) transform.localPosition = localPosition;
            if (lockRotation) transform.localRotation = localRotation;
            if (lockScale) transform.localScale = localScale;
        }
    }
}
