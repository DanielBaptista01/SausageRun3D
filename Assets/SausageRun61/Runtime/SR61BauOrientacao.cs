using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SausageRun61
{
    /// <summary>
    /// Apenas referencias/anatomia da entrada. Nao move nem altera a tampa, colliders ou Rigidbody.
    /// A calculadora trabalha em coordenadas LOCAIS do bau, inclusive com escala/rotacao alteradas.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SR61BauOrientacao : MonoBehaviour
    {
        public MonoBehaviour bauOriginal;
        public Transform pontoInterior;
        public Transform pontoSaida;
        public Transform tampaPivo;
        [Tooltip("Marque somente se a seta verde da previa apontar para a DOBRADICA, nao para a fechadura.")]
        public bool inverterFrente;
        [Range(.025f, .30f)] public float recuoDaBorda = .085f;
        [Range(-.10f, .20f)] public float olhosAcimaDaBorda = .055f;
        [Range(.05f, 1.0f)] public float toleranciaDistanciaJogador = .65f;
        [Range(3f, 35f)] public float aberturaDetectada = 12f;

        [NonSerialized] private Quaternion rotacaoFechada;
        [NonSerialized] private bool capturouRotacao;

        // O Unity pode animar o pivô com atraso, ou a mecânica original pode guardar
        // um estado lógico de tampa aberta. Consultamos PRIMEIRO esse estado, se
        // existir, e usamos o movimento real do pivô como alternativa.
        public bool EstaAberto { get { return TampaAbertaConfiavel(out _); } }

        public bool TampaAbertaConfiavel(out string fonte)
        {
            fonte = "sem referencia";
            if (!tampaPivo) return false;
            bool? estadoOriginal = null;
            string origemOriginal = null;
            if (bauOriginal && bauOriginal.isActiveAndEnabled)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                string[] nomes = {
                    "tampaAberta", "TampaAberta", "estaAberta", "EstaAberta",
                    "bauAberto", "BauAberto", "tampaEstaAberta", "TampaEstaAberta",
                    "isOpen", "IsOpen", "aberto", "Aberto", "aberta", "Aberta",
                    "estaTampaAberta", "EstaTampaAberta", "tampaAbertaAgora"
                };
                Type tipo = bauOriginal.GetType();
                foreach (string nome in nomes)
                {
                    try
                    {
                        FieldInfo campo = tipo.GetField(nome, flags);
                        if (campo != null && campo.FieldType == typeof(bool))
                        { origemOriginal = "campo " + nome; estadoOriginal = (bool)campo.GetValue(bauOriginal); break; }
                        PropertyInfo propriedade = tipo.GetProperty(nome, flags);
                        if (propriedade != null && propriedade.PropertyType == typeof(bool) &&
                            propriedade.GetIndexParameters().Length == 0)
                        { origemOriginal = "propriedade " + nome; estadoOriginal = (bool)propriedade.GetValue(bauOriginal, null); break; }
                    }
                    catch (Exception) { /* campo original pode não ser acessível */ }
                }
            }
            if (!capturouRotacao) CapturarTampaFechada();
            float angulo = capturouRotacao ? Quaternion.Angle(tampaPivo.localRotation, rotacaoFechada) : 0f;
            bool rotacaoAberta = angulo >= Mathf.Max(2f, aberturaDetectada * .35f);
            fonte = (origemOriginal != null ? origemOriginal + "=" + estadoOriginal + " / " : "") +
                "pivo=" + angulo.ToString("F1") + " graus";
            return estadoOriginal == true || rotacaoAberta;
        }

        private void Awake() { CapturarTampaFechada(); }
        public void CapturarTampaFechada()
        {
            if (!tampaPivo) return;
            rotacaoFechada = tampaPivo.localRotation;
            capturouRotacao = true;
        }

        // Se o proprio BauTesouroEsconderijo expuser um bool de estado, usaremos esse valor.
        // Se nao expuser, usamos a posicao REAL do Scooby; jamais a proximidade da camera sozinha.
        public bool ScoobyEstaDentro(Transform scooby)
        {
            if (!scooby || !pontoInterior || !bauOriginal || !bauOriginal.isActiveAndEnabled) return false;
            // Em algumas versoes, 'escondido' vira false ao abrir a tampa, embora
            // Scooby continue fisicamente dentro. Um false nao pode cancelar
            // automaticamente o teste de posicao/volume do proprio bau.
            if (TentarEstadoOriginal(out bool dentro) && dentro) return true;
            // Fallback SEM acesso ao estado privado: exige que a raiz esteja dentro do
            // volume do corpo do bau, nao basta passar PERTO de um bau aberto.
            if (!CalcularLimites(out Bounds corpo)) return false;
            Vector3 raiz = transform.InverseTransformPoint(scooby.position);
            Vector3 marcador = transform.InverseTransformPoint(pontoInterior.position);
            Vector3 escala = transform.lossyScale;
            float folgaX = Mathf.Min(.1f, toleranciaDistanciaJogador / Mathf.Max(.01f, Mathf.Abs(escala.x)) * .12f);
            float folgaZ = Mathf.Min(.1f, toleranciaDistanciaJogador / Mathf.Max(.01f, Mathf.Abs(escala.z)) * .12f);
            bool dentroXZ = raiz.x >= corpo.min.x - folgaX && raiz.x <= corpo.max.x + folgaX &&
                             raiz.z >= corpo.min.z - folgaZ && raiz.z <= corpo.max.z + folgaZ;
            bool dentroAltura = raiz.y >= corpo.min.y - .45f && raiz.y <= corpo.max.y + .25f;
            float distancia = Vector3.Distance(scooby.position, pontoInterior.position);
            return dentroXZ && dentroAltura && distancia <= Mathf.Max(toleranciaDistanciaJogador,
                Mathf.Max(corpo.size.x * Mathf.Abs(escala.x), corpo.size.z * Mathf.Abs(escala.z)));
        }

        private bool TentarEstadoOriginal(out bool dentro)
        {
            dentro = false;
            if (!bauOriginal) return false;
            string[] nomes = { "scoobyDentro", "ScoobyDentro", "estaDentro", "EstaDentro", "jogadorDentro", "JogadorDentro", "escondido", "Escondido", "estaEscondido", "EstaEscondido", "dentroDoBau", "DentroDoBau" };
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type tipo = bauOriginal.GetType();
            foreach (string n in nomes)
            {
                try
                {
                    FieldInfo f = tipo.GetField(n, flags);
                    if (f != null && f.FieldType == typeof(bool)) { dentro = (bool)f.GetValue(bauOriginal); return true; }
                    PropertyInfo p = tipo.GetProperty(n, flags);
                    if (p != null && p.PropertyType == typeof(bool) && p.GetIndexParameters().Length == 0)
                    { dentro = (bool)p.GetValue(bauOriginal, null); return true; }
                }
                catch (Exception) { /* Original pode nao expor estado; posicao do marcador e fallback. */ }
            }
            return false;
        }

        public bool CalcularPose(out Vector3 olho, out Quaternion direcao, out string motivo)
        {
            olho = Vector3.zero;
            direcao = Quaternion.identity;
            motivo = "";
            if (!pontoInterior || !tampaPivo) { motivo = "Faltam pontoInterior ou tampaPivo"; return false; }
            if (!CalcularLimites(out Bounds limites)) { motivo = "Nao foi possivel identificar a geometria do corpo do bau"; return false; }
            Vector3 meio = limites.center;
            Vector3 hinge = transform.InverseTransformPoint(tampaPivo.position);
            Vector3 lado = meio - hinge;
            float hx = Mathf.Max(.01f, limites.extents.x);
            float hz = Mathf.Max(.01f, limites.extents.z);
            Vector3 eixoLocal;
            // Detectar qual eixo do corpo aproxima-se da dobradica. O oposto e a entrada.
            if (Mathf.Max(Mathf.Abs(lado.x) / hx, Mathf.Abs(lado.z) / hz) >= .28f)
            {
                eixoLocal = Mathf.Abs(lado.x) / hx > Mathf.Abs(lado.z) / hz
                    ? new Vector3(Mathf.Sign(lado.x), 0f, 0f)
                    : new Vector3(0f, 0f, Mathf.Sign(lado.z));
            }
            else if (pontoSaida)
            {
                Vector3 saidaLocal = transform.InverseTransformPoint(pontoSaida.position) -
                                     transform.InverseTransformPoint(pontoInterior.position);
                if (Mathf.Abs(saidaLocal.x) + Mathf.Abs(saidaLocal.z) < .01f)
                { motivo = "Dobradiça central e pontoSaida nao indica a entrada"; return false; }
                eixoLocal = Mathf.Abs(saidaLocal.x) > Mathf.Abs(saidaLocal.z)
                    ? new Vector3(Mathf.Sign(saidaLocal.x), 0, 0)
                    : new Vector3(0, 0, Mathf.Sign(saidaLocal.z));
            }
            else { motivo = "Dobradiça central; nao existe pontoSaida para orientar"; return false; }
            if (inverterFrente) eixoLocal = -eixoLocal;
            float frente = Mathf.Abs(eixoLocal.x) > 0.5f ? limites.extents.x : limites.extents.z;
            if (frente < .07f) { motivo = "Corpo do bau pequeno demais para calcular a visao"; return false; }
            float recuo = Mathf.Min(recuoDaBorda, frente * .35f);
            Vector3 localOlho = meio + eixoLocal * (frente - recuo);
            localOlho.y = limites.max.y + olhosAcimaDaBorda;
            olho = transform.TransformPoint(localOlho);
            Vector3 frenteMundo = transform.TransformDirection(eixoLocal);
            frenteMundo.y = 0;
            if (frenteMundo.sqrMagnitude < .01f) { motivo = "Frente do bau sem direcao horizontal valida"; return false; }
            direcao = Quaternion.LookRotation(frenteMundo.normalized, Vector3.up);
            // Nao aceitar visao flutuando dezenas de unidades acima do bau.
            if (Vector3.Distance(olho, transform.TransformPoint(meio)) > Mathf.Max(2f, limites.size.magnitude * Mathf.Max(1.0f, transform.lossyScale.magnitude)))
            { motivo = "Posicao ocular extrema, escala invalida"; return false; }
            return true;
        }

        private bool CalcularLimites(out Bounds total)
        {
            total = default(Bounds);
            bool existe = false;
            foreach (MeshRenderer rend in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (tampaPivo && (rend.transform == tampaPivo || rend.transform.IsChildOf(tampaPivo))) continue;
                string nome = rend.name.ToLowerInvariant();
                if (nome.Contains("tampa") || nome.Contains("osso") || nome.Contains("biscoito") || nome.Contains("fechadura")) continue;
                MeshFilter filtro = rend.GetComponent<MeshFilter>();
                if (!filtro || !filtro.sharedMesh) continue;
                Bounds b = filtro.sharedMesh.bounds;
                Matrix4x4 mundo = transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 v = mundo.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(x,y,z)));
                    if (!existe) { total = new Bounds(v, Vector3.zero); existe = true; }
                    else total.Encapsulate(v);
                }
            }
            return existe && total.size.x > .04f && total.size.y > .04f && total.size.z > .04f;
        }

        private void OnDrawGizmosSelected()
        {
            if (!CalcularPose(out Vector3 o, out Quaternion q, out _)) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(o, .045f);
            Gizmos.DrawLine(o, o + q * Vector3.forward * .45f);
            Gizmos.color = Color.yellow;
            if (tampaPivo) Gizmos.DrawWireSphere(tampaPivo.position, .045f);
        }
    }
}
