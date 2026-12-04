using System;
using UnityEngine;

namespace SausageRun58
{
    /// <summary>Bloqueia tanto o prompt quanto a tecla G quando nao existe alvo proximo da BOCA.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-30000)]
    public sealed class SR58MordidaCurta : MonoBehaviour
    {
        public MonoBehaviour scoobyMordida;
        public Transform referenciaBoca;
        public Transform raizScooby;
        [Range(.15f, .8f)] public float distanciaMaxima = .38f;
        [Range(.10f, .55f)] public float diferencaVerticalMaxima = .26f;
        [Range(-.25f, 1f)] public float minimoFrontal = .05f;
        [Range(0f, .3f)] public float avancarBocaNoEixoZ = .09f;
        public bool bloquearPorObstaculos = true;
        public bool diagnostico;
        public bool emArrasto { get; private set; }
        public bool alvoValido { get; private set; }
        private bool controleEstadoOriginal;
        private readonly Collider[] proximos = new Collider[128];
        private readonly RaycastHit[] oclusao = new RaycastHit[128];
        private bool avisouInput;

        private static bool Mordivel(Transform t)
        {
            while (t)
            {
                foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>())
                    if (b && b.GetType().Name == "ObjetoMordivel") return true;
                t = t.parent;
            }
            return false;
        }
        private bool LinhaLivre(Vector3 a, Vector3 b, Collider alvo)
        {
            Vector3 delta = b - a;
            if (delta.magnitude < .02f) return true;
            int n = Physics.RaycastNonAlloc(a, delta.normalized, oclusao, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            if (n == oclusao.Length) return false; // Falha conservadora: lista saturada.
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = oclusao[i];
                if (h.collider == null) continue;
                if (raizScooby && h.collider.transform.IsChildOf(raizScooby)) continue;
                if (h.collider == alvo || h.collider.transform.IsChildOf(alvo.transform)) continue;
                if (h.distance > .02f && h.distance + .025f < delta.magnitude) return false;
            }
            return true;
        }
        private bool HaMordivelPerto()
        {
            if (!referenciaBoca || !raizScooby) return false;
            Vector3 boca = referenciaBoca.position + raizScooby.forward * avancarBocaNoEixoZ;
            // A direcao do personagem no mundo e +Z local, confirmada pelo modelo importado.
            Vector3 frente = raizScooby.forward;
            int total = Physics.OverlapSphereNonAlloc(boca, distanciaMaxima, proximos,
                ~0, QueryTriggerInteraction.Ignore);
            if (total == proximos.Length) return false;
            for (int i = 0; i < total; i++)
            {
                Collider c = proximos[i];
                if (!c || !c.enabled || c.isTrigger || c.transform.IsChildOf(raizScooby) || !Mordivel(c.transform)) continue;
                Vector3 contato = c.ClosestPoint(boca);
                Vector3 delta = contato - boca;
                if (delta.magnitude > distanciaMaxima || Mathf.Abs(delta.y) > diferencaVerticalMaxima) continue;
                if (delta.sqrMagnitude > .001f && Vector3.Dot(frente, delta.normalized) < minimoFrontal) continue;
                if (bloquearPorObstaculos && !LinhaLivre(boca, contato, c)) continue;
                return true;
            }
            return false;
        }
        private void Awake()
        {
            if (scoobyMordida) controleEstadoOriginal = scoobyMordida.enabled;
        }
        private void Update()
        {
            if (!scoobyMordida || !referenciaBoca || !raizScooby) return;
            bool pressionou = false;
            try { pressionou = (Input.GetKeyDown(KeyCode.G) && SausageRun3D.GrabSideV275.SRGrabSideOnlyV275.CanStartGrabCurrentScooby()) /* SR_GRAB_SIDE_V275 */; }
            catch (InvalidOperationException)
            {
                if (!avisouInput) Debug.LogWarning("[SR58] Input legacy desabilitado. Ajuste Active Input Handling para Both ou integre com novo Input System.", this);
                avisouInput = true; return;
            }
            alvoValido = HaMordivelPerto();
            // O jogo original usa G para alternar entre agarrar e soltar.
            // Nao desativamos o controlador durante um arrasto ativo.
            if (pressionou)
            {
                if (emArrasto) emArrasto = false;
                else if (alvoValido) emArrasto = true;
            }
            bool permitido = alvoValido || emArrasto;
            if (scoobyMordida.enabled != permitido) scoobyMordida.enabled = permitido;
            if (diagnostico && Time.frameCount % 180 == 0)
                Debug.Log("[SR58] Mordida " + (permitido ? "PERMITIDA" : "FORA DO ALCANCE"), this);
        }
        private void OnDisable()
        {
            if (scoobyMordida) scoobyMordida.enabled = controleEstadoOriginal;
        }
    }
}
