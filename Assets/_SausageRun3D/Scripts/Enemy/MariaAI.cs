using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// IA independente dos scripts de movimentacao e escalada do Scooby.
// Unity 6 - necessita de NavMesh criado pelo pacote AI Navigation.
[RequireComponent(typeof(NavMeshAgent))]
public class MariaAI : MonoBehaviour
{
    public enum EstadoMaria
    {
        Patrulhando,
        Investigando,
        Perseguindo,
        Procurando
    }

    [Header("Referencia do jogador")]
    public Transform scooby;

    [Header("Visao e audicao")]
    [Min(1f)] public float alcanceVisao = 8f;
    [Range(20f, 180f)] public float anguloVisao = 110f;
    [Min(0f)] public float alcancePassos = 2.5f;
    [Min(0f)] public float alcanceCorrida = 6f;
    [Min(0f)] public float velocidadeMinimaCorrida = 3.2f;
    [Min(0.1f)] public float alturaOlhosMaria = 1.25f;

    [Header("Movimentacao da Maria")]
    [Min(0.1f)] public float velocidadePatrulha = 1.5f;
    [Min(0.1f)] public float velocidadePerseguicao = 3.3f;
    [Min(0.5f)] public float tempoProcurando = 3.5f;
    [Min(0.2f)] public float segundosAtePerderScooby = 0.8f;

    [Header("Limites da sala (corredor e seguro)")]
    public float limiteFrontalDaSalaZ = -4.7f;
    public float limiteLateralX = 8.6f;
    public float limiteFundoDaSalaZ = 8.7f;
    [Min(0.1f)] public float margemParaDestino = 0.45f;

    [Header("Teste")]
    public bool mostrarEstadoNaTela = true;
    public EstadoMaria estadoAtual = EstadoMaria.Patrulhando;

    private NavMeshAgent agente;
    private CharacterController controladorScooby;
    private Behaviour scriptMovimento;
    private Behaviour scriptEscalada;
    private Vector3 posicaoInicialMaria;
    private Vector3 posicaoInicialScooby;
    private Vector3 ultimaPosicaoScooby;
    private Vector3 ultimaPosicaoConhecida;

    private float tempoSemEnxergar;
    private float tempoRestanteProcura;
    private float proximaPercepcao;
    private float proximaAtualizacaoCaminho;
    private int indicePatrulha;
    private bool capturado;
    private bool avisoNavMeshMostrado;

    // Etapa 31: jogador escondido em um bau com tampa fechada.
    // A Maria ainda investiga a ultima posicao e, depois, volta a patrulhar.
    private bool scoobyEscondidoEmBau;
    public bool ScoobyEscondidoEmBau => scoobyEscondidoEmBau;
    // Unica fonte de verdade para respawn/colecao/game manager.
    public bool CapturouScooby => capturado;

    private bool ScoobyProtegidoNoBau()
    {
        return scooby != null &&
               (scoobyEscondidoEmBau || BauTesouroEsconderijo.ScoobyProtegido(scooby));
    }

    public void DefinirScoobyEscondidoEmBau(bool escondido, Vector3 posicaoBau)
    {
        if (scoobyEscondidoEmBau == escondido) return;
        scoobyEscondidoEmBau = escondido;
        if (escondido)
        {
            // Se Maria ja estava perseguindo, ela nao esquece instantaneamente:
            // investiga o ultimo esconderijo e depois volta a patrulhar.
            if (estadoAtual == EstadoMaria.Perseguindo || estadoAtual == EstadoMaria.Investigando)
            {
                ultimaPosicaoConhecida = posicaoBau;
                estadoAtual = EstadoMaria.Investigando;
                tempoSemEnxergar = segundosAtePerderScooby;
                if (agente != null && agente.isOnNavMesh)
                {
                    agente.speed = velocidadePatrulha;
                    IrAte(ultimaPosicaoConhecida);
                }
            }
        }
        else
        {
            // Evita um pico falso na velocidade medida apos sair do bau.
            if (scooby != null) ultimaPosicaoScooby = scooby.position;
            proximaPercepcao = Time.time + 0.12f;
        }
    }


    // Coordenadas globais, editaveis no Inspector. A Etapa 6B cria
    // rotas em torno dos novos moveis; a NavMesh ajusta cada destino.
    [Header("Pontos da patrulha ampliada")]
    public Vector3[] pontosPatrulha =
    {
        new Vector3(-4f, 0f, -3.2f),
        new Vector3(-4f, 0f, 3.2f),
        new Vector3(4f, 0f, 3.2f),
        new Vector3(4f, 0f, -3.2f)
    };

    private void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        if (scooby == null)
        {
            GameObject jogador = GameObject.Find("Scooby");
            if (jogador != null) scooby = jogador.transform;
        }
    }

    private void Start()
    {
        posicaoInicialMaria = transform.position;
        if (scooby == null)
        {
            Debug.LogError("MariaAI: arraste o objeto Scooby para o campo 'Scooby'.", this);
            enabled = false;
            return;
        }

        posicaoInicialScooby = scooby.position;
        ultimaPosicaoScooby = scooby.position;
        controladorScooby = scooby.GetComponent<CharacterController>();
        scriptMovimento = scooby.GetComponent("ScoobyController") as Behaviour;
        scriptEscalada = scooby.GetComponent("ScoobyEscalada") as Behaviour;

        // Evita o erro 'SetDestination can only be called on an active agent'
        // caso a Maria tenha ficado um pouco fora da area navegavel.
        if (!agente.isOnNavMesh &&
            NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            agente.Warp(hit.position);
        }

        if (agente.isOnNavMesh)
            IniciarPatrulha();
    }

    private void Update()
    {
        if (capturado)
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                ReiniciarTentativa();
            return;
        }

        if (scooby == null) return;

        if (!agente.isOnNavMesh)
        {
            if (!avisoNavMeshMostrado)
            {
                Debug.LogWarning(
                    "MariaAI: Maria nao esta sobre uma NavMesh. " +
                    "Selecione Sala_NavMesh e clique Bake no Inspector.", this);
                avisoNavMeshMostrado = true;
            }
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float velocidadeScooby = Vector3.Distance(scooby.position, ultimaPosicaoScooby) / dt;
        ultimaPosicaoScooby = scooby.position;

        if (Time.time >= proximaPercepcao)
        {
            proximaPercepcao = Time.time + 0.12f;
            AtualizarPercepcao(velocidadeScooby);
        }

        AtualizarComportamento();
    }

    private bool ScoobyDentroDaSala()
    {
        // A janela esta em Z=-5. Ao fugir pelo corredor, Scooby fica seguro.
        return scooby.position.z >= limiteFrontalDaSalaZ &&
               Mathf.Abs(scooby.position.x) <= limiteLateralX &&
               scooby.position.z <= limiteFundoDaSalaZ;
    }

    private void AtualizarPercepcao(float velocidadeScooby)
    {
        // Tampa fechada: nenhuma visao ou ruido do Scooby dentro do bau.
        // AtualizarComportamento continua executando a investigacao/patrulha.
        if (ScoobyProtegidoNoBau()) return;

        bool dentro = ScoobyDentroDaSala();
        bool enxergou = dentro && ConsegueEnxergarScooby();

        if (enxergou)
        {
            estadoAtual = EstadoMaria.Perseguindo;
            ultimaPosicaoConhecida = scooby.position;
            tempoSemEnxergar = 0f;
            agente.speed = velocidadePerseguicao;
            if (Time.time >= proximaAtualizacaoCaminho)
            {
                IrAte(ultimaPosicaoConhecida);
                proximaAtualizacaoCaminho = Time.time + 0.18f;
            }
            return;
        }

        if (estadoAtual == EstadoMaria.Perseguindo)
        {
            tempoSemEnxergar += 0.12f;
            if (tempoSemEnxergar >= segundosAtePerderScooby)
            {
                estadoAtual = EstadoMaria.Investigando;
                agente.speed = velocidadePatrulha;
                IrAte(ultimaPosicaoConhecida);
            }
            return;
        }

        if (!dentro || velocidadeScooby < 0.3f) return;

        float distancia = Vector3.Distance(transform.position, scooby.position);
        float alcance = velocidadeScooby >= velocidadeMinimaCorrida
            ? alcanceCorrida : alcancePassos;

        if (distancia <= alcance)
        {
            ultimaPosicaoConhecida = scooby.position;
            estadoAtual = EstadoMaria.Investigando;
            agente.speed = velocidadePatrulha;
            IrAte(ultimaPosicaoConhecida);
        }
    }

    private bool ConsegueEnxergarScooby()
    {
        Vector3 origem = transform.position + Vector3.up * alturaOlhosMaria;
        Vector3 olhosScooby = scooby.position + Vector3.up * 0.45f;
        Vector3 direcao = olhosScooby - origem;
        float distancia = direcao.magnitude;

        if (distancia > alcanceVisao || distancia < 0.01f) return false;
        if (Vector3.Angle(transform.forward, direcao) > anguloVisao * 0.5f)
            return false;

        return LinhaDeVisaoLivre(origem, olhosScooby);
    }

    private bool LinhaDeVisaoLivre(Vector3 origem, Vector3 destino)
    {
        Vector3 direcao = destino - origem;
        float distancia = direcao.magnitude;
        if (distancia <= 0.01f) return false;

        // RaycastAll permite ignorar os colliders que eventualmente fazem parte
        // do modelo da propria Maria. O primeiro obstaculo real decide a visao.
        RaycastHit[] hits = Physics.RaycastAll(
            origem, direcao / distancia, distancia + 0.15f,
            ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
                continue;

            if (hit.transform == scooby || hit.transform.IsChildOf(scooby))
                return true;

            return false; // Parede, sofa ou qualquer outro obstaculo bloqueia.
        }

        return false;
    }

    private void AtualizarComportamento()
    {
        float distanciaHorizontal = Vector2.Distance(
            new Vector2(transform.position.x, transform.position.z),
            new Vector2(scooby.position.x, scooby.position.z));

        // Captura so quando proximo, dentro da sala e sem atravesar moveis.
        if (!ScoobyProtegidoNoBau() && ScoobyDentroDaSala() && distanciaHorizontal < 0.78f &&
            Mathf.Abs(scooby.position.y - transform.position.y) < 1f &&
            LinhaDeVisaoLivre(transform.position + Vector3.up * alturaOlhosMaria,
                             scooby.position + Vector3.up * 0.45f))
        {
            Capturar();
            return;
        }

        switch (estadoAtual)
        {
            case EstadoMaria.Patrulhando:
                if (pontosPatrulha != null && pontosPatrulha.Length > 0 && ChegouAoDestino())
                {
                    indicePatrulha = (indicePatrulha + 1) % pontosPatrulha.Length;
                    IrAte(pontosPatrulha[indicePatrulha]);
                }
                break;

            case EstadoMaria.Investigando:
                if (ChegouAoDestino())
                {
                    estadoAtual = EstadoMaria.Procurando;
                    tempoRestanteProcura = tempoProcurando;
                    agente.ResetPath();
                }
                break;

            case EstadoMaria.Procurando:
                tempoRestanteProcura -= Time.deltaTime;
                if (tempoRestanteProcura <= 0f)
                    IniciarPatrulha();
                break;
        }
    }

    private bool ChegouAoDestino()
    {
        return !agente.pathPending &&
               (!agente.hasPath || agente.remainingDistance <= 0.7f ||
                agente.pathStatus == NavMeshPathStatus.PathInvalid);
    }

    private bool IrAte(Vector3 destino)
    {
        // Nunca envie a Maria para o corredor, mesmo quando estiver perseguindo.
        float limiteDestinoX = Mathf.Max(0.1f, limiteLateralX - margemParaDestino);
        destino.x = Mathf.Clamp(destino.x, -limiteDestinoX, limiteDestinoX);
        destino.z = Mathf.Clamp(destino.z, limiteFrontalDaSalaZ + margemParaDestino,
                                limiteFundoDaSalaZ - margemParaDestino);
        if (NavMesh.SamplePosition(destino, out NavMeshHit hit, 1.6f, NavMesh.AllAreas) &&
            Mathf.Abs(hit.position.x) <= limiteLateralX &&
            hit.position.z >= limiteFrontalDaSalaZ &&
            hit.position.z <= limiteFundoDaSalaZ)
        {
            agente.isStopped = false;
            return agente.SetDestination(hit.position);
        }
        return false;
    }

    private void IniciarPatrulha()
    {
        estadoAtual = EstadoMaria.Patrulhando;
        agente.speed = velocidadePatrulha;
        if (pontosPatrulha != null && pontosPatrulha.Length > 0)
        {
            indicePatrulha %= pontosPatrulha.Length;
            IrAte(pontosPatrulha[indicePatrulha]);
        }
    }

    private void Capturar()
    {
        // Se a animacao de entrada foi iniciada antes da captura, protege o jogador.
        if (capturado || ScoobyProtegidoNoBau()) return;
        capturado = true;
        // A animacao/camera do bau nunca pode sobreviver a captura real.
        BauTesouroEsconderijo.CancelarEsconderijoPorCaptura(scooby);
        if (agente.isOnNavMesh) agente.ResetPath();
        if (scriptMovimento != null) scriptMovimento.enabled = false;
        if (scriptEscalada != null) scriptEscalada.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log("Maria capturou Scooby! Pressione R para tentar novamente.");
    }

    private void ReiniciarTentativa()
    {
        // Obrigatorio antes do respawn: solta o controle da camera, libera
        // movimentacao e limpa a fase do bau em qualquer tamanho/rotacao.
        BauTesouroEsconderijo.CancelarEsconderijoPorCaptura(scooby);
        // Reinicia somente a tentativa. A bolinha ainda nao e coletavel nesta etapa.
        if (controladorScooby != null) controladorScooby.enabled = false;
        scooby.position = posicaoInicialScooby;
        scooby.rotation = Quaternion.identity;
        if (controladorScooby != null) controladorScooby.enabled = true;

        if (scriptMovimento != null) scriptMovimento.enabled = true;
        if (scriptEscalada != null) scriptEscalada.enabled = true;

        if (agente.isOnNavMesh) agente.Warp(posicaoInicialMaria);
        ultimaPosicaoScooby = scooby.position;
        tempoSemEnxergar = 0f;
        scoobyEscondidoEmBau = false;
        proximaPercepcao = Time.time + 1f;
        capturado = false;
        IniciarPatrulha();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnGUI()
    {
        if (mostrarEstadoNaTela)
        {
            SRV274Relay_68EE06116804.Box("SRV274Relay_68EE06116804_0", new Rect(12, 12, 240, 54),
                "MARIA: " + estadoAtual + "\n" +
                (capturado ? "Capturou Scooby!" : "Evite fazer barulho!"));
        }

        if (capturado)
        {
            float largura = 340f;
            float altura = 150f;
            Rect painel = new Rect((Screen.width - largura) * 0.5f,
                (Screen.height - altura) * 0.5f, largura, altura);
            SRV274Relay_68EE06116804.Box("SRV274Relay_68EE06116804_1", painel, "MARIA PEGOU O SCOOBY!");
            SRV274Relay_68EE06116804.Label("SRV274Relay_68EE06116804_2", new Rect(painel.x + 28, painel.y + 52, 310, 26),
                "Pressione R para tentar novamente.");
            if (GUI.Button(new Rect(painel.x + 85, painel.y + 98, 170, 32),
                    "Recomecar (R)"))
                ReiniciarTentativa();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, alcanceVisao);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, alcanceCorrida);
    }
}

// SR_V274_RELAY | backup em OnGUIBridgeV274/ScriptBackups
internal static class SRV274Relay_68EE06116804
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

