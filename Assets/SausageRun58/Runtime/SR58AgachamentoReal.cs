using System;
using System.Reflection;
using UnityEngine;

namespace SausageRun58
{
    /// <summary>
    /// Interliga estado de agachar JA implementado em ScoobyAgachar e clip existente.
    /// Nunca escala o modelo. Reduz capsule opcionalmente mantendo os pes no chao.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(25000)]
    public sealed class SR58AgachamentoReal : MonoBehaviour
    {
        public MonoBehaviour controleAgachar;
        public Animator animatorReal;
        public string estadoAnimator = "SR58_Agachar_Real";
        public string campoEstadoAgachar = "agachado";
        public KeyCode teclaAlternativa = KeyCode.C;
        public bool usarTeclaSeCampoNaoExistir = true;
        public bool teclaAlternativaEhToggle;
        public bool alterarCapsula = true;
        [Range(.45f, .9f)] public float proporcaoCapsula = .68f;
        [Range(.04f, .4f)] public float transicao = .13f;
        [Range(.01f, .35f)] public float velocidadeCapsula = .14f;
        public bool diagnostico;

        private CapsuleCollider capsula;
        private CharacterController controller;
        private float alturaOriginal, alturaCCOriginal;
        private Vector3 centroOriginal, centroCCOriginal;
        private bool estadoAnterior, toggle, aguardandoLevantar;
        private FieldInfo campo;
        private PropertyInfo propriedade;
        private MonoBehaviour preview;
        private FieldInfo campoAuto;
        private bool autoAnterior, autoCapturado, alertou;
        private float proximaAnimacao;
        private Collider[] vizinhos = new Collider[48];

        private void Awake()
        {
            capsula = GetComponent<CapsuleCollider>();
            controller = GetComponent<CharacterController>();
            if (capsula) { alturaOriginal = capsula.height; centroOriginal = capsula.center; }
            if (controller) { alturaCCOriginal = controller.height; centroCCOriginal = controller.center; }
            if (controleAgachar != null)
            {
                Type t = controleAgachar.GetType();
                campo = t.GetField(campoEstadoAgachar, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                propriedade = t.GetProperty(campoEstadoAgachar, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            foreach (MonoBehaviour m in GetComponentsInChildren<MonoBehaviour>(true))
                if (m && m.GetType().Name == "Scooby3DMapPreview")
                {
                    preview = m;
                    campoAuto = m.GetType().GetField("automaticIdleWalk", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    break;
                }
        }
        private bool Agachado()
        {
            try
            {
                if (controleAgachar && campo != null && campo.FieldType == typeof(bool)) return (bool)campo.GetValue(controleAgachar);
                if (controleAgachar && propriedade != null && propriedade.PropertyType == typeof(bool)) return (bool)propriedade.GetValue(controleAgachar, null);
            }
            catch (Exception ex) { if (!alertou) { Debug.LogWarning("[SR58] Estado agachar nao legivel: " + ex.Message, this); alertou = true; } }
            if (!usarTeclaSeCampoNaoExistir) return false;
            try
            {
                if (teclaAlternativaEhToggle) { if (Input.GetKeyDown(teclaAlternativa)) toggle = !toggle; return toggle; }
                return Input.GetKey(teclaAlternativa) || Input.GetKey(KeyCode.LeftControl);
            }
            catch (InvalidOperationException) { return false; }
        }
        private static Vector3 CentroParaAltura(Vector3 original, float alturaOriginal, float alturaAlvo)
        {
            Vector3 c = original; c.y -= (alturaOriginal - alturaAlvo) * .5f; return c;
        }
        private bool EspacoParaLevantar()
        {
            float r = controller ? controller.radius : (capsula ? capsula.radius : .18f);
            float h = controller ? alturaCCOriginal : (capsula ? alturaOriginal : .55f);
            Vector3 center = transform.TransformPoint(controller ? centroCCOriginal : centroOriginal);
            float rWorld = r * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
            float hWorld = h * Mathf.Abs(transform.lossyScale.y);
            Vector3 up = transform.up;
            Vector3 a = center + up * Mathf.Max(0f, hWorld*.5f-rWorld);
            Vector3 b = center - up * Mathf.Max(0f, hWorld*.5f-rWorld);
            // Somente o espaco acima da cabeça agachada precisa estar livre para levantar.
            // O teste nao considera o piso como obstaculo.
            Vector3 cima = center + up * Mathf.Max(0f, hWorld*.5f-rWorld);
            int n = Physics.OverlapSphereNonAlloc(cima, Mathf.Max(.02f, rWorld*.86f), vizinhos, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (vizinhos[i] && !vizinhos[i].transform.IsChildOf(transform)) return false;
            return true;
        }
        private void AtualizarCapsula(bool agachado)
        {
            if (!alterarCapsula) return;
            if (!agachado && !EspacoParaLevantar()) { aguardandoLevantar = true; return; }
            aguardandoLevantar = false;
            float passo = Time.deltaTime / Mathf.Max(.01f, velocidadeCapsula);
            if (controller)
            {
                float alvo = alturaCCOriginal * (agachado ? proporcaoCapsula : 1f);
                controller.height = Mathf.Lerp(controller.height, alvo, Mathf.Clamp01(passo));
                controller.center = Vector3.Lerp(controller.center, CentroParaAltura(centroCCOriginal, alturaCCOriginal, alvo), Mathf.Clamp01(passo));
            }
            if (capsula)
            {
                float alvo = alturaOriginal * (agachado ? proporcaoCapsula : 1f);
                capsula.height = Mathf.Lerp(capsula.height, alvo, Mathf.Clamp01(passo));
                capsula.center = Vector3.Lerp(capsula.center, CentroParaAltura(centroOriginal, alturaOriginal, alvo), Mathf.Clamp01(passo));
            }
        }
        private void LateUpdate()
        {
            bool agachado = Agachado();
            AtualizarCapsula(agachado);
            agachado = agachado || aguardandoLevantar;
            if (!animatorReal || !animatorReal.isActiveAndEnabled) return;
            if (agachado && (!estadoAnterior || (!animatorReal.IsInTransition(0) &&
                !animatorReal.GetCurrentAnimatorStateInfo(0).IsName(estadoAnimator) && Time.time > proximaAnimacao)))
            {
                proximaAnimacao = Time.time + .30f;
                if (!autoCapturado && preview && campoAuto != null && campoAuto.FieldType == typeof(bool))
                { autoAnterior = (bool)campoAuto.GetValue(preview); autoCapturado = true; campoAuto.SetValue(preview, false); }
                int hash = Animator.StringToHash(estadoAnimator);
                if (animatorReal.HasState(0, hash)) animatorReal.CrossFadeInFixedTime(hash, transicao, 0);
                else if (!alertou) { Debug.LogWarning("[SR58] Estado Crouch nao foi inserido no Animator. Reexecute o instalador.", this); alertou = true; }
            }
            if (!agachado && estadoAnterior)
            {
                if (autoCapturado && preview && campoAuto != null) { campoAuto.SetValue(preview, autoAnterior); autoCapturado = false; }
                if (animatorReal.HasState(0, Animator.StringToHash("Idle"))) animatorReal.CrossFadeInFixedTime("Idle", transicao, 0);
            }
            estadoAnterior = agachado;
        }
        private void OnDisable()
        {
            if (capsula) { capsula.height = alturaOriginal; capsula.center = centroOriginal; }
            if (controller) { controller.height = alturaCCOriginal; controller.center = centroCCOriginal; }
            if (autoCapturado && preview && campoAuto != null) campoAuto.SetValue(preview, autoAnterior);
            autoCapturado = false;
        }
    }
}
