using System;
using System.Reflection;
using UnityEngine;

namespace SausageRun66
{
    /// <summary>
    /// Integra o estado ORIGINAL do ScoobyAgachar ao Animator do modelo 3D.
    /// Não processa WASD, não move o Rigidbody, nem altera a escala/rig.
    /// O AnimatorController dedicado (cópia do original) possui transições
    /// SR66_Agachado -> postura em pé comandadas pelo bool SR66_Agachado.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(20000)]
    public sealed class SR66AgachamentoAnimado : MonoBehaviour
    {
        public MonoBehaviour scoobyAgacharOriginal;
        public Animator animatorScooby;
        [Tooltip("Componente de prévia que assume as animações Idle/Walk no LateUpdate.")]
        public MonoBehaviour controladorPreview;
        [Tooltip("Nome de campo/propriedade bool que já representa o estado de agachar.")]
        public string campoEstado = "agachado";
        public string parametroAnimator = "SR66_Agachado";
        public string nomeEstado = "SR66_Crouch";
        public bool suspenderPreviewEnquantoAgachado = true;
        [Tooltip("Só ativar se o script original NÃO ajusta a cápsula. Nunca altera o Rigidbody.")]
        public bool ajustarCapsulaExistente = false;
        [Range(0.50f, 0.95f)] public float proporcaoAlturaAgachada = 0.72f;
        [Range(0.04f, 0.45f)] public float suavizacaoColisor = 0.14f;
        public bool diagnosticoEmTela = false;

        [Header("Alternativa de entrada SOMENTE se o campo original não existir")]
        public bool permitirTeclaAlternativa = false;
        public KeyCode teclaAlternativa = KeyCode.LeftControl;
        [Tooltip("Ative quando a tecla original alterna agachar/levantar com um toque; desative quando agacha somente ao segurar.")]
        public bool alternarTeclaAlternativa;
        [Tooltip("Apenas para diagnostico no Inspector durante Play Mode. Nunca modifica o movimento.")]
        public bool forcarAgachamentoParaTeste;

        [Header("66B - Dois comandos de agachamento")]
        [Tooltip("CTRL esquerdo/direito: segurar. C: pressionar para alternar. Ambos podem atuar juntos.")]
        public bool usarControlesDuplos = true;
        [Tooltip("Estado da alternancia por C. Somente leitura no Play Mode.")]
        [SerializeField] private bool cAlternado;
        [Tooltip("Estado do Ctrl. Somente leitura no Play Mode.")]
        [SerializeField] private bool ctrlPressionado;
        [SerializeField] private int vezesAlternouC;
        private bool haviaLeituraDeInput;

        private FieldInfo field;
        private PropertyInfo property;
        private bool identificadorValido;
        private bool previewFoiDesativado;
        private bool previewEstadoAnterior;
        private bool agachadoAgora;
        private bool bloqueadoDeLevantar;
        private int hashBool;
        private int hashEstado;
        private bool avisouCampo, avisouAnimator;
        private bool estadoAlternado;
        private CapsuleCollider capsula;
        private CharacterController characterController;
        private float alturaCapsulaOriginal, alturaCCOriginal;
        private Vector3 centroCapsulaOriginal, centroCCOriginal;
        private readonly Collider[] obstaculos = new Collider[64];
        private string diagnostico = "Aguardando Play Mode";
        private int framesComEstado;
        private int framesClipVisivel;

        public bool Agachado { get { return agachadoAgora; } }
        public string Diagnostico { get { return diagnostico; } }

        private void Awake()
        {
            hashBool = Animator.StringToHash(parametroAnimator);
            hashEstado = Animator.StringToHash("Base Layer." + nomeEstado);
            ResolverCampo();
            capsula = GetComponent<CapsuleCollider>();
            characterController = GetComponent<CharacterController>();
            if (capsula && capsula.direction == 1)
            {
                alturaCapsulaOriginal = capsula.height;
                centroCapsulaOriginal = capsula.center;
            }
            else capsula = null;
            if (characterController)
            {
                alturaCCOriginal = characterController.height;
                centroCCOriginal = characterController.center;
            }
        }

        private void ResolverCampo()
        {
            field = null;
            property = null;
            identificadorValido = false;
            if (!scoobyAgacharOriginal || string.IsNullOrEmpty(campoEstado)) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type t = scoobyAgacharOriginal.GetType();
            field = t.GetField(campoEstado, flags);
            if (field != null && field.FieldType == typeof(bool)) { identificadorValido = true; return; }
            field = null;
            property = t.GetProperty(campoEstado, flags);
            if (property != null && property.PropertyType == typeof(bool) && property.CanRead &&
                property.GetIndexParameters().Length == 0) identificadorValido = true;
            else property = null;
        }

        // CORRECAO 66B: CTRL e C sao duas entradas independentes.
        // CTRL: hold -> soltar nao desfaz a alternancia de C.
        // C: toggle somente na borda de pressionamento, nunca no KeyUp.
        // Resultado: CTRL segurado OU C alternado. So fica em pe quando AMBOS false.
        // Lemos uma unica fonte (Input System OU Legacy) para evitar dois toggles
        // no mesmo quadro quando o projeto usa ambos os sistemas de entrada.
        private bool LerDoisComandos()
        {
            bool ctrl = false;
            bool cPressionadoNesteQuadro = false;
            bool encontrouTeclado = false;
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard teclado = UnityEngine.InputSystem.Keyboard.current;
            if (teclado != null)
            {
                ctrl = teclado.leftCtrlKey.isPressed || teclado.rightCtrlKey.isPressed;
                cPressionadoNesteQuadro = teclado.cKey.wasPressedThisFrame;
                encontrouTeclado = true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!encontrouTeclado)
            {
                try
                {
                    ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    cPressionadoNesteQuadro = Input.GetKeyDown(KeyCode.C);
                    encontrouTeclado = true;
                }
                catch (InvalidOperationException) { }
            }
#endif
            haviaLeituraDeInput = encontrouTeclado;
            ctrlPressionado = encontrouTeclado && ctrl;
            if (encontrouTeclado && cPressionadoNesteQuadro)
            {
                cAlternado = !cAlternado;
                vezesAlternouC++;
            }
            return ctrlPressionado || cAlternado;
        }

        // A ponte de animacao tenta LER o estado existente. Se o projeto nao expos
        // um campo/propriedade booleano, espelha a tecla de agachar apenas para a pose.
        // A mecanica original continua responsavel por velocidade, WASD e colisoes.
        private bool LerEstadoOriginal()
        {
            if (forcarAgachamentoParaTeste) return true;
            // 66B prevalece inclusive quando a etapa anterior deixou uma tecla
            // alternativa salva na cena. Evita voltar involuntariamente ao hold de C.
            if (usarControlesDuplos) return LerDoisComandos();
            if (identificadorValido && scoobyAgacharOriginal)
            {
                try
                {
                    return field != null ? (bool)field.GetValue(scoobyAgacharOriginal) :
                        (bool)property.GetValue(scoobyAgacharOriginal, null);
                }
                catch (Exception e)
                {
                    if (!avisouCampo) Debug.LogWarning("[SR66A] Falha lendo '" + campoEstado + "': " + e.Message, this);
                    avisouCampo = true;
                }
            }
            if (!permitirTeclaAlternativa)
            {
                if (!avisouCampo)
                {
                    Debug.LogWarning("[SR66A] Estado bool nao encontrado; habilite o espelhamento da tecla no Inspector.", this);
                    avisouCampo = true;
                }
                return false;
            }
            bool pressionada = false;
            bool inicio = false;
            bool leu = false;
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard teclado = UnityEngine.InputSystem.Keyboard.current;
            if (teclado != null)
            {
                UnityEngine.InputSystem.Controls.KeyControl tecla = null;
                switch (teclaAlternativa)
                {
                    case KeyCode.LeftControl: tecla = teclado.leftCtrlKey; break;
                    case KeyCode.RightControl: tecla = teclado.rightCtrlKey; break;
                    case KeyCode.C: tecla = teclado.cKey; break;
                    case KeyCode.V: tecla = teclado.vKey; break;
                    case KeyCode.X: tecla = teclado.xKey; break;
                    case KeyCode.LeftShift: tecla = teclado.leftShiftKey; break;
                    case KeyCode.RightShift: tecla = teclado.rightShiftKey; break;
                }
                if (tecla != null)
                {
                    pressionada = tecla.isPressed;
                    inicio = tecla.wasPressedThisFrame;
                    leu = true;
                }
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!leu)
            {
                try
                {
                    pressionada = Input.GetKey(teclaAlternativa);
                    inicio = Input.GetKeyDown(teclaAlternativa);
                    leu = true;
                }
                catch (InvalidOperationException) { }
            }
#endif
            if (!leu) return false;
            if (!alternarTeclaAlternativa) return pressionada;
            if (inicio) estadoAlternado = !estadoAlternado;
            return estadoAlternado;
        }

        private void MudarPreview(bool agachado)
        {
            if (!suspenderPreviewEnquantoAgachado || !controladorPreview) return;
            if (agachado && !previewFoiDesativado)
            {
                previewEstadoAnterior = controladorPreview.enabled;
                previewFoiDesativado = true;
                if (previewEstadoAnterior) controladorPreview.enabled = false;
            }
            else if (!agachado && previewFoiDesativado)
            {
                if (controladorPreview) controladorPreview.enabled = previewEstadoAnterior;
                previewFoiDesativado = false;
            }
        }

        private bool ExisteTetoParaImpedirLevantar()
        {
            float alturaEmPe = characterController ? alturaCCOriginal : alturaCapsulaOriginal;
            if (alturaEmPe <= 0.001f) return false;
            Vector3 centro = characterController ? centroCCOriginal : centroCapsulaOriginal;
            float raioLocal = characterController ? characterController.radius : capsula.radius;
            float escalaR = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
            float raio = raioLocal * escalaR;
            float metade = alturaEmPe * Mathf.Abs(transform.lossyScale.y) * 0.5f;
            Vector3 centroMundo = transform.TransformPoint(centro);
            Vector3 topo = centroMundo + transform.up * Mathf.Max(0, metade - raio);
            int n = Physics.OverlapSphereNonAlloc(topo, Mathf.Max(0.02f, raio * 0.90f), obstaculos,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = obstaculos[i];
                if (!c || c.transform == transform || c.transform.IsChildOf(transform)) continue;
                // Ignora o piso: este teste procura objetos acima da postura agachada.
                if (c.bounds.max.y < topo.y - raio * 0.6f) continue;
                return true;
            }
            return false;
        }

        private void AjustarCapsula(bool agachado)
        {
            if (!ajustarCapsulaExistente) return;
            bool alturaReduzida = (capsula && capsula.height < alturaCapsulaOriginal - .02f) ||
                                  (characterController && characterController.height < alturaCCOriginal - .02f);
            if (!agachado && alturaReduzida && ExisteTetoParaImpedirLevantar())
            {
                bloqueadoDeLevantar = true;
                return;
            }
            bloqueadoDeLevantar = false;
            float t = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(.04f, suavizacaoColisor));
            if (capsula)
            {
                float alvo = Mathf.Max(2f * capsula.radius, alturaCapsulaOriginal *
                    (agachado ? proporcaoAlturaAgachada : 1f));
                capsula.height = Mathf.Lerp(capsula.height, alvo, t);
                Vector3 alvoCentro = centroCapsulaOriginal;
                alvoCentro.y -= (alturaCapsulaOriginal - alvo) * .5f;
                capsula.center = Vector3.Lerp(capsula.center, alvoCentro, t);
            }
            if (characterController)
            {
                float alvo = Mathf.Max(2f * characterController.radius, alturaCCOriginal *
                    (agachado ? proporcaoAlturaAgachada : 1f));
                characterController.height = Mathf.Lerp(characterController.height, alvo, t);
                Vector3 alvoCentro = centroCCOriginal;
                alvoCentro.y -= (alturaCCOriginal - alvo) * .5f;
                characterController.center = Vector3.Lerp(characterController.center, alvoCentro, t);
            }
        }

        private void LateUpdate()
        {
            if (!animatorScooby || !animatorScooby.isActiveAndEnabled) return;
            // O script original atualiza em Update; lemos após ele, sem outro input controller.
            bool desejado = LerEstadoOriginal();
            bool estavaBaixo = (capsula && capsula.height < alturaCapsulaOriginal - .02f) ||
                               (characterController && characterController.height < alturaCCOriginal - .02f);
            bool precisaManterAgachado = ajustarCapsulaExistente && !desejado && estavaBaixo && ExisteTetoParaImpedirLevantar();
            agachadoAgora = desejado || precisaManterAgachado;
            MudarPreview(agachadoAgora);
            AjustarCapsula(agachadoAgora);
            if (bloqueadoDeLevantar) agachadoAgora = true;
            animatorScooby.SetBool(hashBool, agachadoAgora);
            if (agachadoAgora) framesComEstado++;
            AnimatorStateInfo info = animatorScooby.GetCurrentAnimatorStateInfo(0);
            if (info.fullPathHash == hashEstado || info.IsName(nomeEstado)) framesClipVisivel++;
            else if (agachadoAgora && framesComEstado > 20 && !avisouAnimator)
            {
                Debug.LogWarning("[SR66] Controle em agachado, mas Animator não entrou em '" + nomeEstado +
                    "'. Verifique outro controlador ou transições.", this);
                avisouAnimator = true;
            }
            if (!agachadoAgora) { framesComEstado = 0; avisouAnimator = false; }
            diagnostico = usarControlesDuplos
                ? "SR66B | Ctrl=" + ctrlPressionado + " | C alternado=" + cAlternado +
                  " | agachado=" + agachadoAgora + " | entradas=" + (haviaLeituraDeInput ? "OK" : "NAO DISPONIVEL") +
                  " | alternancias C=" + vezesAlternouC + " | clip=" + info.IsName(nomeEstado) +
                  " | bloqueio teto=" + bloqueadoDeLevantar
                : "SR66A | fonte=" + (identificadorValido ? "bool original" : permitirTeclaAlternativa ? "tecla " + teclaAlternativa : "INATIVA") +
                  " | agachado=" + agachadoAgora + " | clip=" + info.IsName(nomeEstado) +
                  " | frames clip=" + framesClipVisivel + " | bloqueio teto=" + bloqueadoDeLevantar;
        }

        private void OnDisable()
        {
            cAlternado = false;
            ctrlPressionado = false;
            haviaLeituraDeInput = false;
            if (animatorScooby && animatorScooby.isActiveAndEnabled) animatorScooby.SetBool(hashBool, false);
            MudarPreview(false);
            // Nao sobrescrever a fisica original quando a opcao de capsula NAO foi usada.
            if (ajustarCapsulaExistente && capsula) { capsula.height = alturaCapsulaOriginal; capsula.center = centroCapsulaOriginal; }
            if (ajustarCapsulaExistente && characterController) { characterController.height = alturaCCOriginal; characterController.center = centroCCOriginal; }
            bloqueadoDeLevantar = false;
        }

#if UNITY_EDITOR
        private void OnGUI()
        {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (global::SausageRun3D.InGameV25.SRDebugUIVisibilityV254.HideBottomDiagnostics) return; // V25.4: ocultar somente o HUD de teste

            if (!diagnosticoEmTela || !Application.isPlaying) return;
            SRV273Proxy_90A3F23B1995FB.Box("SRV273Proxy_90A3F23B1995FB_353_0", new Rect(10, Screen.height - 75, Mathf.Min(Screen.width - 20, 740), 58), diagnostico);
        }
#endif
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_90A3F23B1995FB
{
    private static UnityEngine.GameObject target;
    private static void Send(string id, string kind, string text)
    {
        if (!UnityEngine.Application.isPlaying) return;
        if (!target) target = UnityEngine.GameObject.Find("SR_OnGUI_CanvasBridge_V273");
        if (target) target.SendMessage("ReceivePacket", new object[] { id, kind, text ?? "", null }, UnityEngine.SendMessageOptions.DontRequireReceiver);
    }
    public static void Box(string id, UnityEngine.Rect rect, string text) { Send(id,"box",text); }
    public static void Box(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,"box",text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,"box",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,"box",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,"box",""); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,"box",""); }
    public static void Label(string id, UnityEngine.Rect rect, string text) { Send(id,"label",text); }
    public static void Label(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,"label",text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,"label",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,"label",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,"label",""); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,"label",""); }
}

