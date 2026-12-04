using UnityEngine;
using System.Collections.Generic;

namespace SausageRun57
{
    /// <summary>
    /// Opcional: gate da mecânica ScoobyMordida. Exige objeto mordivel perto do
    /// focinho, com alcance tridimensional e linha de visao livre.
    /// Nao habilite se seu controlador de mordida depende de OnDisable para
    /// soltar objetos durante o arrasto (teste sem objeto agarrado primeiro).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-30000)]
    public sealed class SR57LimitadorMordida : MonoBehaviour
    {
        public MonoBehaviour controleMordida;
        public Transform focinhoOuCabeca;
        [Range(.1f, 1.1f)] public float alcanceReal = .55f;
        [Range(.05f, .6f)] public float toleranciaAltura = .30f;
        public bool exigirLinhaLivre = true;
        [Tooltip("Desative se o jogo ainda nao tiver alvo mordivel com Collider.")]
        public bool ativarBloqueioDoControlador = false;
        public bool diagnostico;
        private readonly Collider[] proximos = new Collider[96];
        private bool ultimaHabilitacao;
        private bool configurado;
        private bool segurandoGValido;

        private void Awake()
        {
            if (controleMordida) { ultimaHabilitacao = controleMordida.enabled; configurado = true; }
        }

        private static bool EObjetoMordivel(Transform t)
        {
            while (t != null)
            {
                foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>())
                    if (b != null && b.GetType().Name == "ObjetoMordivel") return true;
                t = t.parent;
            }
            return false;
        }

        private bool ProximoDeAlvo()
        {
            if (!focinhoOuCabeca) return false;
            Vector3 p = focinhoOuCabeca.position;
            int n = Physics.OverlapSphereNonAlloc(p, alcanceReal, proximos, ~0, QueryTriggerInteraction.Ignore);
            if (n == proximos.Length) return false; // Limite excedido: nao arriscar alvo errado.
            for (int i = 0; i < n; i++)
            {
                Collider c = proximos[i];
                if (!c || c.transform.IsChildOf(transform.root) || !EObjetoMordivel(c.transform)) continue;
                Vector3 q = c.ClosestPoint(p);
                Vector3 delta = q - p;
                if (delta.magnitude > alcanceReal || Mathf.Abs(delta.y) > toleranciaAltura) continue;
                if (exigirLinhaLivre && delta.sqrMagnitude > .0001f &&
                    Physics.Raycast(p, delta.normalized, out RaycastHit hit, delta.magnitude, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider != c && !hit.collider.transform.IsChildOf(c.transform.root)) continue;
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!ativarBloqueioDoControlador || !controleMordida || !focinhoOuCabeca) return;
            // A atualizacao desta gate nao tenta controlar objetos ja arrastados.
            // Se o usuario estiver segurando G, continua habilitado ate soltar.
            bool teclaG = false;
            try { teclaG = Input.GetKey(KeyCode.G); }
            catch (System.InvalidOperationException) { return; }
            // Esta rotina nao pode inferir com seguranca se o sistema original
            // usa G em modo toggle ou hold. Para evitar soltar objetos durante
            // o arrasto, a integracao fica DESATIVADA por padrao. Se habilitada,
            // usa um latch somente enquanto G estiver pressionado.
            if (!teclaG) segurandoGValido = false;
            else if (!segurandoGValido) segurandoGValido = ProximoDeAlvo();
            bool habilitar = ProximoDeAlvo() || (teclaG && segurandoGValido);
            if (controleMordida.enabled != habilitar)
            {
                controleMordida.enabled = habilitar;
                if (diagnostico) Debug.Log("[SR57] Mordida: " + (habilitar ? "proxima" : "fora do alcance"), this);
            }
        }
        private void OnDisable()
        {
            if (configurado && controleMordida) controleMordida.enabled = ultimaHabilitacao;
        }
    }
}
