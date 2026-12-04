using System.Collections;
using UnityEngine;

namespace SausageRun3D.MariaIntegration
{
    /// <summary>
    /// Diagnostico de visibilidade da NOVA malha V20.
    /// Nao corrige transformacoes em runtime nem altera qualquer comportamento.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MariaVisualHealthV20 : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer skin;
        [SerializeField] private Animator animator;
        [SerializeField] private bool logDiagnostics = true;
        [SerializeField] private bool keepUpdatedOffscreen = true;

        public void SetReferences(SkinnedMeshRenderer r, Animator a)
        {
            skin = r;
            animator = a;
        }

        private IEnumerator Start()
        {
            if (keepUpdatedOffscreen && skin) skin.updateWhenOffscreen = true;
            yield return null; // Aguarda um frame do Animator para medir a pose real.
            if (!logDiagnostics) yield break;
            if (!skin || !skin.sharedMesh)
            {
                Debug.LogError("[Maria V20] SkinnedMeshRenderer/mesh nao encontrado.", this);
                yield break;
            }
            Bounds b = skin.bounds;
            bool invalid = float.IsNaN(b.center.x) || float.IsNaN(b.center.y) ||
                           float.IsNaN(b.center.z) || float.IsInfinity(b.size.x) ||
                           float.IsInfinity(b.size.y) || float.IsInfinity(b.size.z);
            if (invalid || b.size.sqrMagnitude < 0.0001f)
            {
                Debug.LogWarning("[Maria V20] Bounds invalidos ou pequenos demais. " +
                    "Verifique bind poses, scale dos ossos e curvas dos clipes. Bounds=" + b, this);
            }
            else if (b.size.magnitude > 20f)
            {
                Debug.LogWarning("[Maria V20] Malha com extensao maior que 20 unidades. " +
                    "Verifique escala de importacao do FBX. Bounds=" + b, this);
            }
            else
            {
                Debug.Log("[Maria V20] Modelo e skinning ativos. Bounds=" + b +
                    " | Animator=" + (animator ? animator.enabled.ToString() : "ausente") +
                    " | Caminho=" + TransformPath(transform, skin.transform), this);
            }
        }

        private static string TransformPath(Transform root, Transform child)
        {
            if (!child) return "<null>";
            string path = child.name;
            Transform p = child.parent;
            while (p && p != root)
            {
                path = p.name + "/" + path;
                p = p.parent;
            }
            return path;
        }
    }
}
