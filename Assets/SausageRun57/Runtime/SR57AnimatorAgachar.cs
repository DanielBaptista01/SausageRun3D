using UnityEngine;

namespace SausageRun57
{
    /// <summary>
    /// Bridge visual para a animacao JA EXISTENTE no Animator do Scooby.
    /// Nao altera velocidade, fisica, colisores ou escala do modelo.
    /// Se nao houver estado/parâmetro configurado, nao simula agachamento falso.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(20000)]
    public sealed class SR57AnimatorAgachar : MonoBehaviour
    {
        public Animator animatorScooby;
        [Tooltip("Estado de agachar no Animator: exemplo Crouch, Agachar, Base Layer.Crouch")]
        public string estadoAgachado = "Crouch";
        [Tooltip("Nome opcional de Bool do Animator para agachar. Vazio para usar estado diretamente.")]
        public string parametroBool = "";
        [Tooltip("Ative caso o controle de agachar ja use C ou Ctrl. Ajuste se seu jogo usar outra tecla.")]
        public KeyCode teclaAgachar = KeyCode.LeftControl;
        public KeyCode teclaAlternativa = KeyCode.C;
        public bool usarTeclaAlternativa = true;
        [Range(0.02f, 0.35f)] public float transicaoSegundos = 0.12f;
        [Tooltip("Desative se outro controlador ja liga o estado de agachar.")]
        public bool controlarEstadoDoAnimator = true;
        public bool mostrarAvisos = true;
        private bool agachadoAnterior;
        private bool alertou;

        private void Start()
        {
            if (!animatorScooby) animatorScooby = GetComponentInChildren<Animator>();
            if (!animatorScooby && mostrarAvisos) Debug.LogWarning("[SR57] Sem Animator do Scooby. Configure no Inspector.", this);
        }

        private void LateUpdate()
        {
            if (!controlarEstadoDoAnimator || !animatorScooby || !animatorScooby.isActiveAndEnabled) return;
            bool teclas = false;
            try { teclas = Input.GetKey(teclaAgachar) || (usarTeclaAlternativa && Input.GetKey(teclaAlternativa)); }
            catch (System.InvalidOperationException)
            {
                if (!alertou && mostrarAvisos) Debug.LogWarning("[SR57] Input Legacy desabilitado; nao foi possivel ler agachamento. Use Input Handling Both ou integre o seu Input System.", this);
                alertou = true;
                return;
            }
            if (!string.IsNullOrEmpty(parametroBool))
            {
                foreach (AnimatorControllerParameter p in animatorScooby.parameters)
                    if (p.name == parametroBool && p.type == AnimatorControllerParameterType.Bool)
                    { animatorScooby.SetBool(parametroBool, teclas); agachadoAnterior = teclas; return; }
            }
            if (teclas && !agachadoAnterior)
            {
                int hash = Animator.StringToHash(estadoAgachado);
                if (animatorScooby.HasState(0, hash)) animatorScooby.CrossFadeInFixedTime(hash, transicaoSegundos, 0);
                else if (!alertou && mostrarAvisos)
                {
                    Debug.LogWarning("[SR57] Estado '" + estadoAgachado + "' nao localizado no Animator. Confira o nome do estado (nao do arquivo de animacao).", this);
                    alertou = true;
                }
            }
            agachadoAnterior = teclas;
        }
    }
}
