using System;
using System.Reflection;
using UnityEngine;

namespace SausageRun54
{
    /// <summary>
    /// Renderiza o focinho REAL extraido do FBX como um viewmodel ligado a Camera.
    /// Nao cria geometria falsa, nao modifica PlayerController nem rotacao de camera.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(32090)]
    public sealed class SR54FocinhoPersistente : MonoBehaviour
    {
        public Camera cameraOlhos;
        public Transform focinhoVisual;
        public Renderer visual;
        public Transform scooby;
        [Range(-0.42f, -0.04f)] public float abaixoDoCentro = -0.18f;
        [Range(0.16f, 0.75f)] public float distanciaDaCamera = 0.34f;
        [Range(0.4f, 1.7f)] public float escala = 0.90f;
        [Range(-25f, 25f)] public float inclinacao = 4f;
        [Range(0f, .006f)] public float respiracao = .0012f;
        [Range(0f, 5f)] public float frequenciaRespiracao = 1.6f;
        public bool ocultarDentroDeBau = true;

        private MonoBehaviour guard;
        private FieldInfo campoEspecial;
        private float inicio;

        private void Awake()
        {
            if (cameraOlhos == null) cameraOlhos = GetComponent<Camera>();
            inicio = Time.time;
            foreach (MonoBehaviour b in GetComponents<MonoBehaviour>())
            {
                if (b == null || b == this || b.GetType().Name != "SR53CameraExteriorGuard") continue;
                guard = b;
                campoEspecial = b.GetType().GetField("cameraEspecialAtiva", BindingFlags.Instance | BindingFlags.Public);
                break;
            }
        }

        private void LateUpdate()
        {
            if (focinhoVisual == null || cameraOlhos == null) return;
            // Reparenting repairs a manually moved viewmodel, not the actual Camera.
            if (focinhoVisual.parent != cameraOlhos.transform)
                focinhoVisual.SetParent(cameraOlhos.transform, false);
            bool esconder = false;
            if (ocultarDentroDeBau && guard != null && campoEspecial != null && guard.isActiveAndEnabled)
            {
                object v = campoEspecial.GetValue(guard);
                esconder = v is bool && (bool)v;
            }
            if (visual != null && visual.enabled == esconder) visual.enabled = !esconder;
            // The nose is head-relative in first person: every mouse pitch/yaw/roll
            // preserves its projected screen position, like the dog's own muzzle.
            float pulso = respiracao * Mathf.Sin((Time.time - inicio) * frequenciaRespiracao * 6.2831853f);
            focinhoVisual.localPosition = new Vector3(0f, abaixoDoCentro + pulso, distanciaDaCamera);
            focinhoVisual.localRotation = Quaternion.Euler(inclinacao, 0f, 0f);
            focinhoVisual.localScale = Vector3.one * escala;
        }

        private void OnDrawGizmosSelected()
        {
            if (focinhoVisual == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(focinhoVisual.position, .015f);
        }
    }
}
