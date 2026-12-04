using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Etapa 5: gerencia objetivo, vitoria e recuperacao da bolinha apos captura.
/// Compatibilidade: funciona SEM modificar o MariaAI existente. A MariaAI
/// desativa ScoobyController e ScoobyEscalada quando captura o jogador.
/// </summary>
public class SausageRunGameManager : MonoBehaviour
{
    [Header("Referencias")]
    public Transform scooby;
    public ScoobyController movimentoScooby;
    public ScoobyEscalada escaladaScooby;
    public MariaAI maria;
    public BolinhaColetavel bolinha;

    [Header("Area de vitoria: corredor externo")]
    public float zMaximoParaVitoria = -5.4f;
    public float zMinimoDoCorredor = -8.2f;
    public float xMaximoCorredor = 5.8f;

    [Header("Etapa 38: vitoria somente dentro da casinha")]
    public bool exigirCasinhaParaVencer = false;
    public CasinhaScoobyObjetivo casinhaScooby;

    [Header("Interface")]
    public bool mostrarObjetivo = true;

    public bool Venceu { get; private set; }
    public bool JogadorBloqueado { get { return Venceu || capturadoAgora || (maria != null && maria.CapturouScooby); } }

    private bool capturadoAgora;
    private Vector3 posicaoInicialScooby;
    private Quaternion rotacaoInicialScooby;
    private Vector3 posicaoInicialMaria;

    private void Awake()
    {
        if (scooby == null)
        {
            GameObject go = GameObject.Find("Scooby");
            if (go != null) scooby = go.transform;
        }
        if (scooby != null)
        {
            if (movimentoScooby == null) movimentoScooby = scooby.GetComponent<ScoobyController>();
            if (escaladaScooby == null) escaladaScooby = scooby.GetComponent<ScoobyEscalada>();
            posicaoInicialScooby = scooby.position;
            rotacaoInicialScooby = scooby.rotation;
        }
        if (maria == null) maria = FindFirstObjectByType<MariaAI>();
        if (exigirCasinhaParaVencer && casinhaScooby == null)
            casinhaScooby = FindFirstObjectByType<CasinhaScoobyObjetivo>(FindObjectsInactive.Include);
        if (bolinha == null) bolinha = FindFirstObjectByType<BolinhaColetavel>();
        if (maria != null) posicaoInicialMaria = maria.transform.position;
    }

    private void Update()
    {
        if (Venceu)
        {
            if (TeclaReiniciarPressionada()) ReiniciarPartida();
            return;
        }

        // A IA existente desativa AMBOS os scripts quando Scooby e capturado.
        // Durante a escalada apenas ScoobyController e desativado, evitando
        // confundir uma escalada normal com a captura pela Maria.
        // Etapa 39: o bau desativa AMBOS para animar a entrada. Isso NAO e captura.
        bool capturadoNesteFrame = maria != null && maria.CapturouScooby;

        if (capturadoNesteFrame && !capturadoAgora && bolinha != null)
            bolinha.RestaurarBolinha();

        capturadoAgora = capturadoNesteFrame;
        if (capturadoAgora || scooby == null || bolinha == null || !bolinha.Carregada)
            return;

        Vector3 p = scooby.position;
        bool estaNoCorredor = p.z <= zMaximoParaVitoria &&
            p.z >= zMinimoDoCorredor && Mathf.Abs(p.x) <= xMaximoCorredor;

        // Na Etapa 38, voltar ao corredor NAO basta. E preciso entrar na casinha.
        if (!exigirCasinhaParaVencer && estaNoCorredor) ConcluirPartida();
    }

    private static bool TeclaReiniciarPressionada()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.R);
#else
        return false;
#endif
    }

    /// <summary>
    /// Entrada publica e segura para a casinha finalizar a partida.
    /// Nao libera vitoria apenas por voltar ao corredor.
    /// </summary>
    public bool TentarVencerNaCasinha(CasinhaScoobyObjetivo casinha)
    {
        if (!exigirCasinhaParaVencer || Venceu || capturadoAgora ||
            casinhaScooby == null || casinha != casinhaScooby ||
            scooby == null || bolinha == null || !bolinha.Carregada)
            return false;

        DesafioBiscoitos desafio = FindFirstObjectByType<DesafioBiscoitos>(FindObjectsInactive.Include);
        if (desafio != null && !desafio.BolinhaLiberada) return false;

        if (!casinhaScooby.ScoobyEstaDentro(scooby)) return false;

        ConcluirPartida();
        return true;
    }

    private void ConcluirPartida()
    {
        Venceu = true;
        if (movimentoScooby != null) movimentoScooby.enabled = false;
        if (escaladaScooby != null) escaladaScooby.enabled = false;

        if (maria != null)
        {
            maria.enabled = false;
            NavMeshAgent agente = maria.GetComponent<NavMeshAgent>();
            if (agente != null && agente.isOnNavMesh)
            {
                agente.isStopped = true;
                agente.ResetPath();
            }
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log(exigirCasinhaParaVencer
            ? "VITORIA! Scooby levou a bolinha para dentro da casinha!"
            : "VITORIA! Scooby voltou ao corredor com a bolinha!");
    }

    private void ReiniciarPartida()
    {
        BauTesouroEsconderijo.CancelarEsconderijoPorCaptura(scooby);
        Scene cena = SceneManager.GetActiveScene();
        if (cena.buildIndex >= 0)
        {
            SceneManager.LoadScene(cena.buildIndex);
            return;
        }

        // Alternativa para cenas que ainda nao foram incluidas no Build Profile.
        Debug.LogWarning("Cena nao esta no Build Profile: reiniciando objetos manualmente.");
        if (bolinha != null) bolinha.RestaurarBolinha();
        if (scooby != null)
        {
            CharacterController cc = scooby.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            scooby.SetPositionAndRotation(posicaoInicialScooby, rotacaoInicialScooby);
            if (cc != null) cc.enabled = true;
        }
        if (maria != null)
        {
            NavMeshAgent agente = maria.GetComponent<NavMeshAgent>();
            if (agente != null && agente.isOnNavMesh)
            {
                agente.Warp(posicaoInicialMaria);
                agente.isStopped = false;
            }
            maria.estadoAtual = MariaAI.EstadoMaria.Patrulhando;
            maria.enabled = true;
        }
        if (movimentoScooby != null) movimentoScooby.enabled = true;
        if (escaladaScooby != null) escaladaScooby.enabled = true;
        capturadoAgora = false;
        Venceu = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnGUI()
    {
        if (mostrarObjetivo && !Venceu)
        {
            string objetivo = bolinha != null && bolinha.Carregada
                ? (exigirCasinhaParaVencer
                    ? "BOLINHA ENCONTRADA!\nVolte ao corredor e entre na CASINHA!"
                    : "BOLINHA ENCONTRADA!\nVolte pela janela para o corredor.")
                : "OBJETIVO\nEntre na sala e encontre a bolinha.";
            SRV274Relay_FA91F75E460E.Box("SRV274Relay_FA91F75E460E_0", new Rect(Mathf.Max(10f, Screen.width - 310f), 12f, 298f, 64f), objetivo);
        }

        if (!Venceu) return;

        const float w = 390f;
        const float h = 185f;
        Rect painel = new Rect((Screen.width - w) * 0.5f,
            (Screen.height - h) * 0.5f, w, h);
        SRV274Relay_FA91F75E460E.Box("SRV274Relay_FA91F75E460E_1", painel, "SCOOBY CONSEGUIU!");
        SRV274Relay_FA91F75E460E.Label("SRV274Relay_FA91F75E460E_2", new Rect(painel.x + 35f, painel.y + 52f, 340f, 55f),
            exigirCasinhaParaVencer
                ? "Bolinha entregue na casinha do Scooby!\nSausage Run 3D — Vitoria!"
                : "Voce resgatou a bolinha e escapou da Maria!\nSausage Run 3D — Vitoria!");
        if (GUI.Button(new Rect(painel.x + 110f, painel.y + 124f, 170f, 36f),
            "Jogar novamente (R)"))
        {
            ReiniciarPartida();
        }
    }
}

// SR_V274_RELAY | backup em OnGUIBridgeV274/ScriptBackups
internal static class SRV274Relay_FA91F75E460E
{
    private static UnityEngine.GameObject target;
    private static void Send(string id, string text)
    {
        if (!UnityEngine.Application.isPlaying) return;
        if (!target) target = UnityEngine.GameObject.Find("SR_OnGUI_CanvasBridge_V273");
        if (target) target.SendMessage("ReceivePacket", new object[] { id, "visual", text ?? string.Empty, null }, UnityEngine.SendMessageOptions.DontRequireReceiver);
    }
    public static void Box(string id, UnityEngine.Rect rect, string text) { Send(id, text); }
    public static void Box(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id, text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id, content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id, content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id, string.Empty); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id, string.Empty); }
    public static void Label(string id, UnityEngine.Rect rect, string text) { Send(id, text); }
    public static void Label(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id, text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id, content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id, content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id, string.Empty); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id, string.Empty); }
}

