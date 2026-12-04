using System;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SausageRun61
{
    /// <summary>
    /// Etapa 64: restaura o primeiro-person original ao sair do bau e limita o olhar aberto.
    /// Substitui SR61VisaoBauAberto sem criar um terceiro controlador.
    /// Não cria um segundo controlador. Tampa, escuro fechado, saída, IA e movimento seguem
    /// sob responsabilidade do BauTesouroEsconderijo original.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(32000)]
    public sealed class SR61VisaoBauAberto : MonoBehaviour
    {
        public Transform scooby;
        public Camera cameraDosOlhos;

        [Header("Olhar - somente com a tampa aberta")]
        [Range(0.02f, 0.40f)] public float sensibilidadeNovoInput = 0.115f;
        [Range(0.10f, 5f)] public float sensibilidadeInputLegado = 1.25f;
        [Range(5f, 50f)] public float limiteHorizontal = 25f;
        [Range(0f, 25f)] public float limiteVertical = 0f;
        public bool orientarScoobyParaEntrada = true;
        public bool capturarCursorEnquantoAberto = true;
        public bool logDiagnostico = false;

        [Header("Etapa 64 - retorno seguro a primeira pessoa")]
        public bool restaurarPrimeiraPessoaAoSair = true;
        [Range(.15f, 1f)] public float intervaloProtecaoDeSaida = .45f;
        [Tooltip("Referencia externa da camera, salva no modo de edicao, ANTES de entrar no bau.")]
        [SerializeField] private Transform parentPrimeiraPessoa;
        [SerializeField] private Vector3 localPrimeiraPessoa;
        [SerializeField] private Quaternion rotacaoPrimeiraPessoa = Quaternion.identity;
        [SerializeField] private bool posePrimeiraPessoaSalva;
        [SerializeField] private bool cameraPrimeiraPessoaAtiva = true;

        public bool TransicaoSaidaAtiva { get { return Application.isPlaying && Time.unscaledTime < suspenderBarreiraAte; } }
        public bool PosePrimeiraPessoaSalva { get { return posePrimeiraPessoaSalva && parentPrimeiraPessoa; } }
        public string EstadoTransicao { get { return estadoTransicao; } }

        // Invocado pelo instalador UMA VEZ fora do Play Mode. Nao registra a camera do bau.
        public bool RegistrarPosePrimeiraPessoaDaCena()
        {
            if (Application.isPlaying || !cameraDosOlhos || !scooby) return false;
            Transform t = cameraDosOlhos.transform;
            if (!t.IsChildOf(scooby)) return false;
            parentPrimeiraPessoa = t.parent;
            localPrimeiraPessoa = t.localPosition;
            rotacaoPrimeiraPessoa = t.localRotation;
            cameraPrimeiraPessoaAtiva = true; // Retorno exige a camera dos olhos ativa.
            posePrimeiraPessoaSalva = true;
            return true;
        }

        public SR61BauOrientacao BauAtual { get { return bauAtual; } }
        public bool ModoVisaoAberta { get { return aberto; } }
        public bool EstaEscondidoEmBau { get { return bauAtual != null && bauAtual.ScoobyEstaDentro(scooby); } }
        public string DiagnosticoMouse { get { return diagnosticoMouse; } }
        public Vector2 UltimoDeltaMouse { get { return ultimoDeltaMouse; } }
        public int QuadrosComMouse { get { return quadrosComMouse; } }
        public Vector2 AngulosOlhar { get { return new Vector2(yaw, pitch); } }
        public bool CameraTemFoco { get { return JanelaDeJogoComFoco(); } }
        public string FonteMouse { get { return fonteMouse; } }
        public string StatusAcao { get { return statusAcao; } }

        private SR61BauOrientacao[] baus = new SR61BauOrientacao[0];
        private SR61BauOrientacao bauAtual;
        private bool aberto;
        private float yaw, pitch;
        private Vector3 posicaoAlvo;
        private Quaternion rotacaoBase;
        private bool baseValida;
        private bool capturouCursor;
        private CursorLockMode cursorOriginal;
        private bool cursorOriginalVisivel;
        private float proximaDescoberta;
        private string ultimaFalha;
        private Vector2 deltaAcumulado;
        private Vector2 ultimoDeltaMouse;
        private int quadrosComMouse;
        private string fonteMouse = "nenhuma";
        private string diagnosticoMouse = "Aguardando entrada no bau";
        private string statusAcao = "Input System nao disponivel";
        private float suspenderBarreiraAte = -1f;
        private int quadrosRestaurando;
        private string estadoTransicao = "fora do bau";
        private Camera[] camerasNormais = new Camera[0];
        private bool[] camerasNormaisAtivas = new bool[0];
        private bool camerasCapturadas;
        private bool chegouAEntrar;
        private Vector3 posicaoAntesBau;
        private AudioListener audioDosOlhos;
        private bool audioAntesBau;
        private Vector3 posicaoParaSaida;
        private bool saiuComMarcador;
        private int totalRestauracoes;
        private SR61BauOrientacao ultimoBauDaSaida;
        private float ignorarReentradaAte = -1f;
        private bool pedidoSaida;
        private int quadroPedidoSaida;
        private bool avisouSemPose;
        private bool cursorDesbloqueadoPosicaoValida;
        private Vector2 ultimaPosicaoCursor;
#if ENABLE_INPUT_SYSTEM
        private InputAction acaoOlhar;
        private Vector2 deltaAcaoPendente;
#endif

        private void Awake()
        {
            if (!cameraDosOlhos) cameraDosOlhos = GetComponent<Camera>();
            // Captura SOMENTE enquanto fora do bau; nunca substitui a pose do Editor.
            if (!posePrimeiraPessoaSalva && cameraDosOlhos && scooby &&
                cameraDosOlhos.transform.IsChildOf(scooby))
            {
                parentPrimeiraPessoa = cameraDosOlhos.transform.parent;
                localPrimeiraPessoa = cameraDosOlhos.transform.localPosition;
                rotacaoPrimeiraPessoa = cameraDosOlhos.transform.localRotation;
                cameraPrimeiraPessoaAtiva = true; // Retorno exige a camera dos olhos ativa.
                posePrimeiraPessoaSalva = true;
            }
            audioDosOlhos = cameraDosOlhos ? cameraDosOlhos.GetComponent<AudioListener>() : null;
            audioAntesBau = audioDosOlhos && audioDosOlhos.enabled;
            CapturarCamerasNormais();
            Descobrir();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += AntesDeRenderizarSRP;
            Camera.onPreCull += AntesDeRenderizarBuiltin;
#if ENABLE_INPUT_SYSTEM
            acaoOlhar = new InputAction("SR61B_MouseBau", InputActionType.PassThrough, "<Mouse>/delta");
            acaoOlhar.performed += ReceberAcaoOlhar;
            statusAcao = "Criada, aguardando tampa aberta";
#endif
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= AntesDeRenderizarSRP;
            Camera.onPreCull -= AntesDeRenderizarBuiltin;
            FinalizarOlharAberto();
            if (Application.isPlaying && chegouAEntrar && restaurarPrimeiraPessoaAoSair)
                RestaurarPrimeiraPessoa();
#if ENABLE_INPUT_SYSTEM
            if (acaoOlhar != null)
            {
                acaoOlhar.performed -= ReceberAcaoOlhar;
                acaoOlhar.Disable();
                acaoOlhar.Dispose();
                acaoOlhar = null;
            }
#endif
            bauAtual = null;
            baseValida = false;
        }

        private void CapturarCamerasNormais()
        {
            if (camerasCapturadas) return;
            camerasNormais = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            camerasNormaisAtivas = new bool[camerasNormais.Length];
            for (int i = 0; i < camerasNormais.Length; ++i)
                camerasNormaisAtivas[i] = camerasNormais[i] && camerasNormais[i].enabled;
            camerasCapturadas = true;
        }

        private void RestaurarPrimeiraPessoa()
        {
            if (!restaurarPrimeiraPessoaAoSair || !posePrimeiraPessoaSalva ||
                !parentPrimeiraPessoa || !cameraDosOlhos)
            {
                if (!avisouSemPose)
                {
                    Debug.LogError("[SR64] Camera FP sem referencia salva. Use o instalador da Etapa 64 ANTES de testar.", this);
                    avisouSemPose = true;
                }
                return;
            }
            Transform t = cameraDosOlhos.transform;
            if (t.parent != parentPrimeiraPessoa) t.SetParent(parentPrimeiraPessoa, false);
            t.localPosition = localPrimeiraPessoa;
            t.localRotation = rotacaoPrimeiraPessoa;
            cameraDosOlhos.enabled = cameraPrimeiraPessoaAtiva;
            if (audioDosOlhos) audioDosOlhos.enabled = audioAntesBau;
            if (camerasCapturadas)
                for (int i = 0; i < camerasNormais.Length; ++i)
                {
                    Camera c = camerasNormais[i];
                    if (c && c != cameraDosOlhos)
                    {
                        // Nao reativar a camera antiga do Scooby nem Main Camera ao sair.
                        // Podem provocar a percepcao de terceira pessoa mesmo com o FP correto.
                        string nome = c.name;
                        if (nome == "CameraScooby" || nome == "Main Camera" ||
                            (scooby && c.transform.IsChildOf(scooby))) c.enabled = false;
                        else c.enabled = camerasNormaisAtivas[i];
                    }
                }
        }

        private void EncerrarBauERecuperarVisao(SR61BauOrientacao antigo)
        {
            FinalizarOlharAberto();
            if (!chegouAEntrar) return;
            saiuComMarcador = antigo && antigo.pontoSaida;
            if (saiuComMarcador) posicaoParaSaida = antigo.pontoSaida.position;
            // IMPORTANTE: nunca teleportar o Scooby por conta propria. O bau original cuida da saida.
            // O guard 59 deve deixar essa transicao terminar antes de aplicar recuos fisicos.
            suspenderBarreiraAte = Time.unscaledTime + Mathf.Max(.15f, intervaloProtecaoDeSaida);
            ignorarReentradaAte = Time.unscaledTime + .85f;
            ultimoBauDaSaida = antigo;
            pedidoSaida = false;
            quadrosRestaurando = 3;
            estadoTransicao = "saindo: restaurando camera FP e pausando SR59";
            RestaurarPrimeiraPessoa();
            totalRestauracoes++;
            Debug.Log("[SR64] Saida do bau: camera local FP restaurada #" + totalRestauracoes +
                ". Scooby nao foi teleportado pela 64. Recuo do SR59 suspenso brevemente.", this);
            chegouAEntrar = false;
        }

        private void Descobrir()
        {
            baus = FindObjectsByType<SR61BauOrientacao>(FindObjectsSortMode.None);
            proximaDescoberta = Time.unscaledTime + 3f;
        }

        private void AtualizarBauAtivo()
        {
            if (Time.unscaledTime >= proximaDescoberta) Descobrir();
            SR61BauOrientacao candidato = null;
            float menor = float.MaxValue;
            foreach (SR61BauOrientacao b in baus)
            {
                if (!b || !b.enabled || !b.gameObject.activeInHierarchy ||
                    (b == ultimoBauDaSaida && Time.unscaledTime < ignorarReentradaAte) ||
                    !b.ScoobyEstaDentro(scooby)) continue;
                float d = b.pontoInterior ? (scooby.position - b.pontoInterior.position).sqrMagnitude : float.PositiveInfinity;
                if (d < menor) { menor = d; candidato = b; }
            }
            if (candidato == bauAtual) return;
            SR61BauOrientacao anterior = bauAtual;
            if (anterior) EncerrarBauERecuperarVisao(anterior);
            else FinalizarOlharAberto();
            bauAtual = candidato;
            yaw = pitch = 0f;
            baseValida = false;
            if (bauAtual)
            {
                pedidoSaida = false;
                chegouAEntrar = true;
                posicaoAntesBau = scooby.position;
                quadrosRestaurando = 0;
                suspenderBarreiraAte = -1f;
                estadoTransicao = "dentro do bau";
            }
            if (logDiagnostico) Debug.Log("[SR64] Bau atual: " + (bauAtual ? bauAtual.name : "nenhum"), this);
        }

        private bool JanelaDeJogoComFoco()
        {
            // 62R: NUNCA consultar EditorWindow.focusedWindow. No modo Play Focused,
            // ele pode apontar para Inspector, janela de jogo destacada ou ser null
            // mesmo quando o mouse esta se movendo na aba Game.
            // O Input System nao precisa dessa verificacao para coletar delta.
            return Application.isFocused || Cursor.lockState == CursorLockMode.Locked;
        }

#if ENABLE_INPUT_SYSTEM
        private void ReceberAcaoOlhar(InputAction.CallbackContext contexto)
        {
            if (!aberto) return;
            Vector2 delta = contexto.ReadValue<Vector2>();
            if (delta.sqrMagnitude > 0.000001f)
                deltaAcaoPendente += delta; // Acumula mesmo se Input System atualizar no FixedUpdate.
        }
#endif

        private void IniciarOlharAberto()
        {
            aberto = true;
            yaw = pitch = 0f;
            deltaAcumulado = Vector2.zero;
            cursorDesbloqueadoPosicaoValida = false;
            quadrosComMouse = 0;
            fonteMouse = "aguardando movimento";
#if ENABLE_INPUT_SYSTEM
            deltaAcaoPendente = Vector2.zero;
            if (acaoOlhar != null && !acaoOlhar.enabled) acaoOlhar.Enable();
            statusAcao = acaoOlhar != null ? "Acao independente ATIVA" : "Acao nao criada";
#endif
            CapturarCursor();
            if (logDiagnostico) Debug.Log("[SR61B] Tampa aberta: InputAction do bau habilitada.", this);
        }

        private void FinalizarOlharAberto()
        {
            aberto = false;
            deltaAcumulado = Vector2.zero;
            ultimoDeltaMouse = Vector2.zero;
            cursorDesbloqueadoPosicaoValida = false;
#if ENABLE_INPUT_SYSTEM
            deltaAcaoPendente = Vector2.zero;
            if (acaoOlhar != null && acaoOlhar.enabled) acaoOlhar.Disable();
            statusAcao = "Acao desativada (fora do bau aberto)";
#endif
            LiberarCursor();
        }

        private string fonteTampa = "nao detectada";

        private void SincronizarEstadoAberto()
        {
            if (!bauAtual) return;
            bool abrir = bauAtual.TampaAbertaConfiavel(out fonteTampa);
            if (abrir && !aberto) IniciarOlharAberto();
            else if (!abrir && aberto) FinalizarOlharAberto();
        }

        // A mecanica ORIGINAL usa ESPACO para sair. Registrar a intencao impede que
        // o detector geometrico trate o Scooby como "ainda dentro" por 1-2 frames
        // quando o pontoSaida fica junto da parede exterior do bau.
        private bool ComandoSaidaDoBau()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            try { return Input.GetKeyDown(KeyCode.Space); }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }

        // Mantemos a leitura no Update, mas a ação de entrada é independente do PlayerInput
        // e permanece habilitada mesmo que a mecânica original desative seu mapa de ações.
        private void Update()
        {
            if (!Application.isPlaying) return;
            AtualizarBauAtivo();
            if (bauAtual && ComandoSaidaDoBau())
            {
                pedidoSaida = true;
                quadroPedidoSaida = Time.frameCount;
            }
            SincronizarEstadoAberto();
            if (!aberto || !bauAtual) return;
            // 62R: ler mouse independentemente do foco relatado pelo Editor.
            // O SO/Unity devolve delta=0 quando nao existe movimento para a Game View.
            // A verificacao antiga descartava eventos validos durante Play Focused.
            if (JanelaDeJogoComFoco()) GarantirCursor();
            Vector2 movimento = Vector2.zero;
            string origem = "sem delta";
#if ENABLE_INPUT_SYSTEM
            if (deltaAcaoPendente.sqrMagnitude > 0.000001f)
            {
                movimento = deltaAcaoPendente * sensibilidadeNovoInput;
                origem = "InputAction independente <Mouse>/delta";
            }
            else if (Mouse.current != null)
            {
                Vector2 d = Mouse.current.delta.ReadValue();
                if (d.sqrMagnitude > 0.000001f)
                {
                    movimento = d * sensibilidadeNovoInput;
                    origem = "Mouse.current.delta";
                }
            }
            deltaAcaoPendente = Vector2.zero;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (movimento.sqrMagnitude < 0.000001f)
            {
                try
                {
                    // Unity 6: delta de posicao funciona com CursorLockMode.Locked.
                    Vector3 raw = Input.mousePositionDelta;
                    if (raw.sqrMagnitude > 0.000001f)
                    {
                        movimento = new Vector2(raw.x, raw.y) * sensibilidadeNovoInput;
                        origem = "Input.mousePositionDelta (Unity 6)";
                    }
                    else
                    {
                        Vector2 eixos = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
                        if (eixos.sqrMagnitude > 0.000001f)
                        {
                            movimento = eixos * sensibilidadeInputLegado;
                            origem = "Input.GetAxisRaw";
                        }
                    }
                }
                catch (Exception) { /* Entrada Legacy desabilitada: ação independente continua. */ }
            }
#endif
            // Último recurso: posição absoluta APENAS quando cursor não está travado.
            // Quando Locked, a posição fica no centro da tela e NÃO mede movimento.
            if (movimento.sqrMagnitude < 0.000001f && Cursor.lockState != CursorLockMode.Locked)
            {
                Vector2 pos = Vector2.zero;
                bool valida = false;
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current != null) { pos = Mouse.current.position.ReadValue(); valida = true; }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
                if (!valida) { Vector3 p = Input.mousePosition; pos = new Vector2(p.x, p.y); valida = true; }
#endif
                if (valida && cursorDesbloqueadoPosicaoValida)
                {
                    Vector2 d = pos - ultimaPosicaoCursor;
                    if (d.sqrMagnitude > 0.000001f)
                    {
                        movimento = d * sensibilidadeNovoInput;
                        origem = "posicao cursor (fallback)";
                    }
                }
                ultimaPosicaoCursor = pos;
                cursorDesbloqueadoPosicaoValida = valida;
            }
            else if (Cursor.lockState == CursorLockMode.Locked) cursorDesbloqueadoPosicaoValida = false;

            if (movimento.sqrMagnitude > 0.000001f)
            {
                // Limite por frame impede salto de camera ao recuperar foco.
                movimento = Vector2.ClampMagnitude(movimento, 35f);
                deltaAcumulado += movimento;
                ultimoDeltaMouse = movimento;
                fonteMouse = origem;
                quadrosComMouse++;
                diagnosticoMouse = "OK: delta recebido por " + origem;
            }
            else
            {
                ultimoDeltaMouse = Vector2.zero;
                diagnosticoMouse = "Sem delta. Clique em GAME e mova o mouse. Cursor=" + Cursor.lockState;
            }
        }

        private void OnApplicationFocus(bool foco)
        {
            if (!foco) { deltaAcumulado = Vector2.zero; cursorDesbloqueadoPosicaoValida = false; }
            else if (aberto) GarantirCursor();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !cameraDosOlhos || !scooby) return;
            AtualizarBauAtivo();
            if (pedidoSaida && bauAtual && Time.frameCount > quadroPedidoSaida)
            {
                // O BauTesouroEsconderijo executou o comando no frame anterior.
                // Mesmo se a verificacao de volume ainda considerar o Scooby dentro,
                // encerramos SOMENTE a camera auxiliar: sem teleportar personagem.
                SR61BauOrientacao saindo = bauAtual;
                EncerrarBauERecuperarVisao(saindo);
                bauAtual = null;
                baseValida = false;
            }
            if (!bauAtual)
            {
                // Os scripts originais podem atualizar a camera em LateUpdate antes deste.
                // Nas tres primeiras renderizacoes apos SAIR, nossa pose FP conhecida prevalece.
                if (quadrosRestaurando > 0)
                {
                    RestaurarPrimeiraPessoa();
                    quadrosRestaurando--;
                }
                else if (!TransicaoSaidaAtiva) estadoTransicao = "fora do bau / FP entregue ao controle normal";
                return;
            }
            if (!bauAtual.CalcularPose(out posicaoAlvo, out rotacaoBase, out string motivo))
            {
                baseValida = false;
                FinalizarOlharAberto();
                if (ultimaFalha != motivo)
                {
                    ultimaFalha = motivo;
                    Debug.LogWarning("[SR61B] " + bauAtual.name + ": " + motivo, bauAtual);
                }
                return;
            }
            baseValida = true;
            if (orientarScoobyParaEntrada) scooby.rotation = rotacaoBase;
            SincronizarEstadoAberto();
            if (!aberto) return; // Fechado: escuridao original.
            if (JanelaDeJogoComFoco()) GarantirCursor();
            Vector2 delta = deltaAcumulado;
            deltaAcumulado = Vector2.zero;
            yaw = Mathf.Clamp(yaw + delta.x, -Mathf.Min(limiteHorizontal, 30f), Mathf.Min(limiteHorizontal, 30f));
            // Primeiro-person de observacao pela entrada: sem girar para a traseira/ceu.
            pitch = Mathf.Clamp(pitch - delta.y, -Mathf.Min(limiteVertical, 10f), Mathf.Min(limiteVertical, 10f));
            AplicarPose();
        }

        private void AplicarPose()
        {
            if (!aberto || !baseValida || !cameraDosOlhos) return;
            cameraDosOlhos.transform.SetPositionAndRotation(posicaoAlvo,
                rotacaoBase * Quaternion.Euler(pitch, yaw, 0f));
        }
        private void AntesDeRenderizarSRP(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == cameraDosOlhos) AplicarPose();
        }
        private void AntesDeRenderizarBuiltin(Camera cam)
        {
            if (cam == cameraDosOlhos) AplicarPose();
        }

        private void CapturarCursor()
        {
            if (!capturarCursorEnquantoAberto || capturouCursor) return;
            cursorOriginal = Cursor.lockState;
            cursorOriginalVisivel = Cursor.visible;
            capturouCursor = true;
            GarantirCursor();
        }
        private void GarantirCursor()
        {
            if (!capturarCursorEnquantoAberto || !aberto || !JanelaDeJogoComFoco()) return;
            if (!capturouCursor)
            {
                cursorOriginal = Cursor.lockState;
                cursorOriginalVisivel = Cursor.visible;
                capturouCursor = true;
            }
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        private void LiberarCursor()
        {
            if (!capturouCursor) return;
            Cursor.lockState = cursorOriginal;
            Cursor.visible = cursorOriginalVisivel;
            capturouCursor = false;
        }
#if UNITY_EDITOR
        private void OnGUI()
        {
        if (global::SausageRun3D.InGameV26.SRLegacyDebugOverlayGateV261.SuppressDebugOverlay) return; // SR_V261_DEBUG_GUI_GUARD

            if (!Application.isPlaying || !logDiagnostico) return;
            const float altura = 65f;
            float largura = Mathf.Max(280f, Mathf.Min(760f, Screen.width - 18f));
            Rect fundo = new Rect(9f, Screen.height - altura - 10f, largura, altura);
            SRV273Proxy_494E85C1EC9504.Box("SRV273Proxy_494E85C1EC9504_555_0", fundo, "");
            SRV273Proxy_494E85C1EC9504.Label("SRV273Proxy_494E85C1EC9504_556_1", new Rect(fundo.x + 6f, fundo.y + 3f, fundo.width - 12f, 20f),
                "[63 MOUSE] " + diagnosticoMouse + " | fonte=" + fonteMouse);
            SRV273Proxy_494E85C1EC9504.Label("SRV273Proxy_494E85C1EC9504_558_2", new Rect(fundo.x + 6f, fundo.y + 23f, fundo.width - 12f, 20f),
                "yaw=" + yaw.ToString("F1") + " pitch=" + pitch.ToString("F1") +
                " amostras=" + quadrosComMouse + " foco=" + JanelaDeJogoComFoco() +
                " aberto61=" + aberto);
            SRV273Proxy_494E85C1EC9504.Label("SRV273Proxy_494E85C1EC9504_562_3", new Rect(fundo.x + 6f, fundo.y + 43f, fundo.width - 12f, 19f),
                "bau=" + (bauAtual ? bauAtual.name : "NAO DETECTADO") +
                " | tampa=" + fonteTampa + " | " + statusAcao);
            if (TransicaoSaidaAtiva)
                SRV273Proxy_494E85C1EC9504.Label("SRV273Proxy_494E85C1EC9504_566_4", new Rect(fundo.x + 6f, fundo.y - 20f, fundo.width - 12f, 20f),
                    "[64] " + estadoTransicao + " | restauracoes=" + totalRestauracoes);
        }
#endif
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_494E85C1EC9504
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

