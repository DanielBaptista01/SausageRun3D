using System;
using System.Reflection;
using UnityEngine;

namespace SausageRun65
{
    /// <summary>
    /// Etapa 65: filtro acionado diretamente pela leitura de G do ScoobyMordida.
    /// Nao movimenta objetos, nao liga/desliga o ScoobyMordida, nao controla o mouse.
    /// A instalacao injeta APENAS a chamada PermiteG(this) no ponto de entrada de G.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SR65AlcanceMordida : MonoBehaviour
    {
        public MonoBehaviour controladorOriginal;
        public Transform raizScooby;
        public Transform referenciaBoca;
        [Header("Alcance do FOCINHO ate o Collider, em unidades Unity")]
        [Range(0.12f, 0.65f)] public float alcance = 0.30f;
        [Range(0.08f, 0.50f)] public float diferencaVerticalMaxima = 0.23f;
        [Range(-0.15f, 0.60f)] public float direcaoMinima = -0.02f;
        [Range(0f, 0.30f)] public float deslocamentoFrontalBoca = 0.10f;
        public bool exigirLinhaLivre = true;
        public bool mostrarDiagnostico = false;

        public string ultimoResultado = "Aguardando G";
        public string ultimoAlvo = "nenhum";
        public float ultimaDistancia = -1f;
        public int gBloqueados;
        public int gAutorizados;

        private readonly Collider[] candidatos = new Collider[192];
        private readonly RaycastHit[] bloqueios = new RaycastHit[192];

        /// <summary>Chamada APENAS quando G foi pressionado (recebe o proprio controlador).</summary>
        public static bool PermiteG(MonoBehaviour controlador)
        {
            if (!controlador) return false;
            SR65AlcanceMordida filtro = controlador.GetComponent<SR65AlcanceMordida>();
            if (!filtro) filtro = controlador.GetComponentInParent<SR65AlcanceMordida>();
            if (!filtro || !filtro.enabled || !filtro.gameObject.activeInHierarchy)
            {
                Debug.LogError("[SR65] G bloqueado: filtro de mordida nao encontrado ou desativado em " + controlador.name);
                return false; // Fail closed: NUNCA permitir G sem validacao.
            }
            return filtro.ValidarPressao(controlador);
        }

        public bool ValidarPressao(MonoBehaviour controlador)
        {
            if (!raizScooby || !referenciaBoca)
            {
                ultimoResultado = "BLOQUEADO: referencia do Scooby/focinho ausente";
                gBloqueados++;
                return false;
            }
            // Soltar o objeto que ja esta na boca nao deve ser bloqueado pelo alcance.
            if (EstadoSegurandoConfirmado(controlador))
            {
                ultimoResultado = "LIBERADO: G para SOLTAR objeto ja segurado";
                gAutorizados++;
                return true;
            }
            Collider alvo;
            float dist;
            string motivo;
            bool permitido = EncontrarAlvo(out alvo, out dist, out motivo);
            ultimoAlvo = alvo ? alvo.name : "nenhum";
            ultimaDistancia = dist;
            ultimoResultado = (permitido ? "LIBERADO: " : "BLOQUEADO: ") + motivo;
            if (permitido) gAutorizados++; else gBloqueados++;
            if (mostrarDiagnostico) Debug.Log("[SR65] " + ultimoResultado + " | distancia=" + dist.ToString("F3"), this);
            return permitido;
        }

        private static bool NomeDeEstado(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("segur") || n.Contains("arrast") || n.Contains("agarr") ||
                   n.Contains("carreg") || n.Contains("held") || n.Contains("grabbed") || n.Contains("drag") ||
                   n.Contains("objetomordido");
        }

        private static bool EstadoSegurandoConfirmado(MonoBehaviour controlador)
        {
            if (!controlador) return false;
            // Le SOMENTE campos que indicam explicitamente segurando/arrastando.
            // Nao confundir alvo proximo com objeto segurado.
            Type t = controlador.GetType();
            while (t != null && t != typeof(MonoBehaviour))
            {
                FieldInfo[] campos = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (FieldInfo f in campos)
                {
                    if (!NomeDeEstado(f.Name)) continue;
                    try
                    {
                        object valor = f.GetValue(controlador);
                        if (valor is bool && (bool)valor) return true;
                        if (valor is Component && (Component)valor &&
                            (f.Name.ToLowerInvariant().Contains("segur") || f.Name.ToLowerInvariant().Contains("mordid") ||
                             f.Name.ToLowerInvariant().Contains("arrast") || f.Name.ToLowerInvariant().Contains("agarr"))) return true;
                        if (valor is GameObject && (GameObject)valor &&
                            (f.Name.ToLowerInvariant().Contains("segur") || f.Name.ToLowerInvariant().Contains("mordid") ||
                             f.Name.ToLowerInvariant().Contains("arrast") || f.Name.ToLowerInvariant().Contains("agarr"))) return true;
                    }
                    catch (Exception) { /* campo nao acessivel: sem liberar automaticamente */ }
                }
                t = t.BaseType;
            }
            return false;
        }

        private static Transform RaizMordivel(Transform t)
        {
            while (t)
            {
                MonoBehaviour[] componentes = t.GetComponents<MonoBehaviour>();
                for (int i = 0; i < componentes.Length; i++)
                    if (componentes[i] && componentes[i].GetType().Name == "ObjetoMordivel") return t;
                t = t.parent;
            }
            return null;
        }

        private bool LinhaDesobstruida(Vector3 origem, Vector3 contato, Transform dono)
        {
            Vector3 delta = contato - origem;
            float comprimento = delta.magnitude;
            if (comprimento < 0.012f) return true;
            int n = Physics.RaycastNonAlloc(origem, delta / comprimento, bloqueios, comprimento,
                ~0, QueryTriggerInteraction.Ignore);
            if (n == bloqueios.Length) return false;
            for (int i = 0; i < n; i++)
            {
                Collider col = bloqueios[i].collider;
                if (!col || !col.enabled) continue;
                if (raizScooby && col.transform.IsChildOf(raizScooby)) continue;
                if (col.transform.IsChildOf(dono)) continue;
                if (bloqueios[i].distance > 0.01f && bloqueios[i].distance < comprimento - 0.015f)
                    return false;
            }
            return true;
        }

        public bool EncontrarAlvo(out Collider melhorCol, out float melhorDist, out string motivo)
        {
            melhorCol = null;
            melhorDist = -1f;
            motivo = "nenhum mordivel ao alcance";
            if (!raizScooby || !referenciaBoca) { motivo = "focinho/scooby nao configurado"; return false; }
            Vector3 origem = referenciaBoca.position + raizScooby.forward * deslocamentoFrontalBoca;
            Vector3 frente = raizScooby.forward;
            // Query real por superficie. Pivot do objeto nao deve influenciar.
            int count = Physics.OverlapSphereNonAlloc(origem, alcance, candidatos, ~0,
                QueryTriggerInteraction.Collide);
            if (count == candidatos.Length) { motivo = "muitos colliders na area (fail-closed)"; return false; }
            float menor = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Collider c = candidatos[i];
                if (!c || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                if (raizScooby && c.transform.IsChildOf(raizScooby)) continue;
                Transform dono = RaizMordivel(c.transform);
                if (!dono) continue; // avalia TODOS os colliders de uma mesma raiz.
                Vector3 contato = c.ClosestPoint(origem);
                Vector3 delta = contato - origem;
                float d = delta.magnitude;
                if (d > alcance + 0.0005f || Mathf.Abs(delta.y) > diferencaVerticalMaxima) continue;
                Vector3 plano = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (plano.sqrMagnitude > 0.0004f &&
                    Vector3.Dot(frente, plano.normalized) < direcaoMinima) continue;
                if (exigirLinhaLivre && !LinhaDesobstruida(origem, contato, dono)) continue;
                if (d < menor) { menor = d; melhorCol = c; }
            }
            if (!melhorCol) return false;
            melhorDist = menor;
            motivo = melhorCol.name + " a " + menor.ToString("F2") + "m do focinho";
            return true;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!raizScooby || !referenciaBoca) return;
            Vector3 p = referenciaBoca.position + raizScooby.forward * deslocamentoFrontalBoca;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(p, alcance);
            Gizmos.DrawRay(p, raizScooby.forward * alcance);
        }
#endif
    }
}
