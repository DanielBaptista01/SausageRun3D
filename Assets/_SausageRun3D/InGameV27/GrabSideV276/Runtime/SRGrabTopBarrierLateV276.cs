using UnityEngine;

namespace SausageRun3D.GrabSideV276
{
    /// <summary>
    /// Etapa FINAL de LateUpdate. Restaura a pose travada depois dos scripts
    /// originais que tentam arrastar o movel durante o frame.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30000)]
    public sealed class SRGrabTopBarrierLateV276 : MonoBehaviour
    {
        public SRGrabTopBarrierV276 barrier;

        private void Awake()
        {
            if (!barrier) barrier = GetComponent<SRGrabTopBarrierV276>();
        }

        private void LateUpdate()
        {
            if (barrier && barrier.isActiveAndEnabled)
                barrier.ReconcileAfterGameplay();
        }
    }
}
