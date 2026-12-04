using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Correcao 31K: tampa articulada pela borda traseira real da malha,
/// sem depender do pivo legado ou alterar a hierarquia, visual ou dimensoes.
/// Entrada/saida e camera adaptam-se ao tamanho do bau (Etapa 31I).
/// Compativel com baus duplicados, redimensionados uniformemente e girados em Y.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-500)]
public sealed class BauTesouroEsconderijo : MonoBehaviour
{
    [Header("Referencias da Etapa 31")]
    public Transform scooby;
    public MariaAI maria;
    public Transform tampaPivo;
    public Transform pontoInterior;
    public Transform pontoSaida;
    public Collider[] collidersTampa;

    [Header("Interacao")]
    [Min(0.5f)] public float alcanceInteracao = 1.55f;
    [Min(20f)] public float velocidadeTampaGraus = 145f;
    [Range(85f, 110f)] public float anguloAbertura = 97f;
    [Min(0.25f)] public float duracaoEntrada = 0.80f;
    public bool mostrarInstrucoes = true;

    [Header("Correcao da tampa e do esconderijo")]
    public bool corrigirDobradicaDaEtapa31 = true;
    public bool centralizarCameraNoInterior = true;
    public bool ocultarModeloScoobyEnquantoDentro = true;
    [Tooltip("Percentual da altura interna do bau (0 a 1); escala automaticamente.")]
    [Range(0.28f, 0.58f)] public float alturaOlhosDentro = 0.42f;

    [Header("Etapa 31C - Visao e tampa")]
    public bool fecharAutomaticamenteAoEntrar = true;
    public bool escurecerQuandoFechado = true;
    [Tooltip("Campo mantido por compatibilidade de cenas antigas. A camera de espiar usa a borda real do bau.")]
    [Range(0.64f, 0.90f)] public float alturaOlhosTampaAberta = 0.77f;
    [Range(0.5f, 5f)] public float sensibilidadeVisaoDentro = 1.65f;
    [Range(50f, 100f)] public float anguloMaximoOlharLateral = 70f;
    [Range(0f, 55f)] public float velocidadeEscurecimento = 25f;

    private static readonly List<BauTesouroEsconderijo> Todos = new List<BauTesouroEsconderijo>();
    private static BauTesouroEsconderijo ocupadoGlobal;
    private Collider[] collidersProprios;
    private enum Fase { Fora, Entrando, Dentro, Saindo }
    private Fase fase = Fase.Fora;
    private bool tampaAberta;
    private float anguloAtual;
    private bool escondidoNotificado;
    private CharacterController controlador;
    private bool controladorEstavaAtivo;
    private readonly Dictionary<Behaviour, bool> comportamentosPausados = new Dictionary<Behaviour, bool>();
    private readonly Dictionary<Renderer, bool> renderersJogador = new Dictionary<Renderer, bool>();
    private Camera cameraJogador;
    private Vector3 cameraPosicaoLocalAntiga;
    private Quaternion cameraRotacaoLocalAntiga;
    private Quaternion rotacaoScoobyAntes;
    // Correcao 31K: nao alteramos o Transform da dobradica ou a hierarquia.
    // A animacao roda as PECAS da tampa em torno de uma borda medida na propria malha.
    // As poses fechadas sao guardadas na referencia LOCAL da raiz do bau.
    private sealed class PecaTampa
    {
        public Transform parte;
        public Vector3 posicaoFechadaNaRaiz;
        public Quaternion rotacaoFechadaNaRaiz;
        public Vector3 posicaoLocalOriginal;
        public Quaternion rotacaoLocalOriginal;
    }
    private readonly List<PecaTampa> pecasTampa = new List<PecaTampa>();
    private Vector3 eixoTraseiroLocal;
    private bool tampaRigValido;
    private bool cameraPosicaoSalva;
    private float anguloOlharHorizontal;
    private float anguloOlharVertical = -17f;
    private float opacidadeEscuro;
    private string aviso;
    private float avisoAte;

    // Os limites deixam de usar medidas fixas (0.93, -0.98, 1.18 etc.) da Etapa 31.
    // Cada bau possui um referencial local e dimensoes reais diferentes.
    private enum FaceBau { Frente, Tras, Esquerda, Direita }
    private FaceBau faceEntrada = FaceBau.Frente;
    private float planoCameraAnterior;
    private bool planoCameraSalvo;
    private bool geometriaAvisada;

    private struct GeometriaBau
    {
        public Bounds exterior;
        public float pisoInternoY, bordaY;
        public float interiorMinX, interiorMaxX, interiorMinZ, interiorMaxZ;
        public float CentroX { get { return (interiorMinX + interiorMaxX) * 0.5f; } }
        public float CentroZ { get { return (interiorMinZ + interiorMaxZ) * 0.5f; } }
    }

    private float MetrosEmLocal(float metros, Vector3 eixo)
    {
        return metros / Mathf.Max(0.0001f, transform.TransformVector(eixo).magnitude);
    }

    private static bool BoundsParteLocal(Transform raiz, Transform parte, out Bounds resultado)
    {
        resultado = new Bounds();
        if (parte == null) return false;
        Bounds b;
        MeshFilter filtro = parte.GetComponent<MeshFilter>();
        BoxCollider caixa = parte.GetComponent<BoxCollider>();
        if (filtro != null && filtro.sharedMesh != null) b = filtro.sharedMesh.bounds;
        else if (caixa != null) b = new Bounds(caixa.center, caixa.size);
        else return false;
        bool primeiro = true;
        for (int xi = -1; xi <= 1; xi += 2)
        for (int yi = -1; yi <= 1; yi += 2)
        for (int zi = -1; zi <= 1; zi += 2)
        {
            Vector3 pontoParte = b.center + Vector3.Scale(b.extents, new Vector3(xi, yi, zi));
            Vector3 pontoRaiz = raiz.InverseTransformPoint(parte.TransformPoint(pontoParte));
            if (primeiro) { resultado = new Bounds(pontoRaiz, Vector3.zero); primeiro = false; }
            else resultado.Encapsulate(pontoRaiz);
        }
        return !primeiro;
    }

    private bool MedirGeometria(out GeometriaBau g)
    {
        g = new GeometriaBau();
        Transform fundo = ProcurarFilho("Fundo_Bau");
        Transform frente = ProcurarFilho("Parede_Frente");
        Transform tras = ProcurarFilho("Parede_Tras");
        Transform esquerda = ProcurarFilho("Parede_Esquerda");
        Transform direita = ProcurarFilho("Parede_Direita");
        Bounds bf, bFr, bTr, bEs, bDi;
        bool okFundo = BoundsParteLocal(transform, fundo, out bf);
        bool okFrente = BoundsParteLocal(transform, frente, out bFr);
        bool okTras = BoundsParteLocal(transform, tras, out bTr);
        bool okEsquerda = BoundsParteLocal(transform, esquerda, out bEs);
        bool okDireita = BoundsParteLocal(transform, direita, out bDi);

        bool iniciou = false;
        Bounds total = new Bounds();
        if (okFundo) { total = bf; iniciou = true; }
        if (okFrente) { if (iniciou) total.Encapsulate(bFr); else { total = bFr; iniciou = true; } }
        if (okTras) { if (iniciou) total.Encapsulate(bTr); else { total = bTr; iniciou = true; } }
        if (okEsquerda) { if (iniciou) total.Encapsulate(bEs); else { total = bEs; iniciou = true; } }
        if (okDireita) { if (iniciou) total.Encapsulate(bDi); else { total = bDi; iniciou = true; } }
        if (!iniciou) return false;
        if (total.size.x <= 0.001f || total.size.y <= 0.001f || total.size.z <= 0.001f) return false;

        g.exterior = total;
        g.pisoInternoY = okFundo ? bf.max.y : total.min.y + total.size.y * 0.16f;
        g.bordaY = total.max.y;
        g.interiorMinX = okEsquerda ? bEs.max.x : total.min.x + total.size.x * 0.09f;
        g.interiorMaxX = okDireita ? bDi.min.x : total.max.x - total.size.x * 0.09f;
        g.interiorMinZ = okFrente ? bFr.max.z : total.min.z + total.size.z * 0.09f;
        g.interiorMaxZ = okTras ? bTr.min.z : total.max.z - total.size.z * 0.09f;
        if (g.interiorMaxX <= g.interiorMinX || g.interiorMaxZ <= g.interiorMinZ)
        {
            g.interiorMinX = total.min.x + total.size.x * 0.12f;
            g.interiorMaxX = total.max.x - total.size.x * 0.12f;
            g.interiorMinZ = total.min.z + total.size.z * 0.12f;
            g.interiorMaxZ = total.max.z - total.size.z * 0.12f;
        }
        return g.bordaY > g.pisoInternoY + 0.001f;
    }

    // Todos os deslocamentos externos sao medidos em METROS reais, nao em
    // unidades locais que ficam erradas ao aplicar escala no bau.
    private Vector3 PosicaoForaLocal(GeometriaBau g, FaceBau face, float afastamentoMetros)
    {
        Vector3 p = new Vector3(g.CentroX, g.exterior.min.y, g.CentroZ);
        switch (face)
        {
            case FaceBau.Frente: p.z = g.exterior.min.z - MetrosEmLocal(afastamentoMetros, Vector3.forward); break;
            case FaceBau.Tras: p.z = g.exterior.max.z + MetrosEmLocal(afastamentoMetros, Vector3.forward); break;
            case FaceBau.Esquerda: p.x = g.exterior.min.x - MetrosEmLocal(afastamentoMetros, Vector3.right); break;
            case FaceBau.Direita: p.x = g.exterior.max.x + MetrosEmLocal(afastamentoMetros, Vector3.right); break;
        }
        return p;
    }

    private Vector3 PosicaoSobreBordaLocal(GeometriaBau g, FaceBau face, bool fora)
    {
        Vector3 p = new Vector3(g.CentroX, g.bordaY + MetrosEmLocal(0.12f, Vector3.up), g.CentroZ);
        float deltaX = MetrosEmLocal(0.06f, Vector3.right);
        float deltaZ = MetrosEmLocal(0.06f, Vector3.forward);
        switch (face)
        {
            case FaceBau.Frente: p.z = fora ? g.exterior.min.z - deltaZ : Mathf.Lerp(g.interiorMinZ, g.CentroZ, 0.30f); break;
            case FaceBau.Tras: p.z = fora ? g.exterior.max.z + deltaZ : Mathf.Lerp(g.interiorMaxZ, g.CentroZ, 0.30f); break;
            case FaceBau.Esquerda: p.x = fora ? g.exterior.min.x - deltaX : Mathf.Lerp(g.interiorMinX, g.CentroX, 0.30f); break;
            case FaceBau.Direita: p.x = fora ? g.exterior.max.x + deltaX : Mathf.Lerp(g.interiorMaxX, g.CentroX, 0.30f); break;
        }
        return p;
    }

    private FaceBau FaceMaisProxima(GeometriaBau g, Vector3 jogadorMundo)
    {
        FaceBau melhor = FaceBau.Frente;
        float distancia = float.PositiveInfinity;
        for (int i = 0; i < 4; i++)
        {
            FaceBau face = (FaceBau)i;
            Vector3 p = transform.TransformPoint(PosicaoForaLocal(g, face, 0.08f));
            float d = (p - jogadorMundo).sqrMagnitude;
            if (d < distancia) { distancia = d; melhor = face; }
        }
        return melhor;
    }

    private Vector3 PontoInteriorMedido(GeometriaBau g)
    {
        float y = Mathf.Lerp(g.pisoInternoY, g.bordaY, 0.06f);
        return transform.TransformPoint(new Vector3(g.CentroX, y, g.CentroZ));
    }

    private bool ColliderDoBau(Collider c)
    {
        if (c == null) return false;
        if (c.transform == transform) return true;
        if (!c.transform.IsChildOf(transform)) return false;
        return c.GetComponentInParent<BauTesouroEsconderijo>() == this;
    }

    // Busca piso fisico abaixo da saida. NUNCA usa o antigo Scooby_Saida,
    // que pode estar longe, nem teleporta para uma area sem superficie.
    private bool EncontrarChao(Vector3 candidato, GeometriaBau g, out Vector3 seguro)
    {
        seguro = candidato;
        float topoMundo = transform.TransformPoint(new Vector3(g.CentroX, g.bordaY, g.CentroZ)).y;
        Vector3 inicio = new Vector3(candidato.x, Mathf.Max(candidato.y, topoMundo) + 1.6f, candidato.z);
        RaycastHit[] hits = Physics.RaycastAll(inicio, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (ColliderDoBau(hit.collider)) continue;
            if (scooby != null && hit.collider.transform.IsChildOf(scooby)) continue;
            if (hit.normal.y < 0.65f) continue;
            string nome = hit.collider.name.ToLowerInvariant();
            string pai = hit.collider.transform.parent != null ? hit.collider.transform.parent.name.ToLowerInvariant() : "";
            if (nome.Contains("teto") || nome.Contains("ceiling") || nome.Contains("parede") ||
                nome.Contains("wall") || nome.Contains("roof") || pai.Contains("teto") ||
                pai.Contains("ceiling")) continue;
            bool piso = nome.Contains("chao") || nome.Contains("piso") || nome.Contains("floor") ||
                nome.Contains("corredor") || pai.Contains("piso") || pai.Contains("floor") ||
                nome.Contains("ground") || pai.Contains("ground");
            // Evitar usar o teto, uma prateleira ou uma mesa como piso de saida.
            Bounds b = hit.collider.bounds;
            if (!piso && (b.size.x < 2.0f || b.size.z < 2.0f || b.size.y > 0.20f)) continue;
            if (Mathf.Abs(hit.point.y - transform.TransformPoint(new Vector3(g.CentroX, g.exterior.min.y, g.CentroZ)).y) > 1.4f) continue;
            seguro = new Vector3(candidato.x, hit.point.y + 0.025f, candidato.z);
            return true;
        }
        return false;
    }

    private bool TentarSaida(GeometriaBau g, out Vector3 destino, out FaceBau face)
    {
        destino = Vector3.zero;
        face = faceEntrada;
        FaceBau[] faces = { faceEntrada, FaceBau.Frente, FaceBau.Tras, FaceBau.Esquerda, FaceBau.Direita };
        float raio = controlador != null ? Mathf.Max(0.12f, controlador.radius) : 0.22f;
        foreach (FaceBau op in faces)
        {
            Vector3 local = PosicaoForaLocal(g, op, raio + 0.20f);
            Vector3 candidato = transform.TransformPoint(local);
            Vector3 pisoSeguro;
            if (!EncontrarChao(candidato, g, out pisoSeguro)) continue;
            if (!SaidaLivre(pisoSeguro)) continue;
            destino = pisoSeguro;
            face = op;
            return true;
        }
        return false;
    }

    public bool ScoobyDentro { get { return fase != Fase.Fora; } }
    public bool TampaFechada { get { return !tampaAberta && anguloAtual <= 4f; } }

    // Etapa 39: Protecao vale durante TODA a entrada, permanencia e saida,
    // mesmo se a tampa estiver aberta. Usa o estado real, nao os scripts pausados.
    public static bool ScoobyProtegido(Transform jogador)
    {
        return jogador != null && ocupadoGlobal != null &&
               ocupadoGlobal.isActiveAndEnabled && ocupadoGlobal.scooby == jogador &&
               ocupadoGlobal.fase != Fase.Fora;
    }

    /// <summary>
    /// Remove qualquer estado de esconderijo antes do respawn. Seguro inclusive
    /// quando a captura e a animacao de entrada ocorreram no mesmo frame.
    /// </summary>
    public static void CancelarEsconderijoPorCaptura(Transform jogador)
    {
        if (jogador == null) return;
        // Uma captura durante uma animacao pode interrompe-la a qualquer instante.
        if (ocupadoGlobal != null && ocupadoGlobal.scooby == jogador)
            ocupadoGlobal.LiberarJogador();
        // Protecao contra estados de copia legada ou referencias ja invalidadas.
        for (int i = Todos.Count - 1; i >= 0; i--)
        {
            BauTesouroEsconderijo bau = Todos[i];
            if (bau == null) { Todos.RemoveAt(i); continue; }
            if (bau.scooby == jogador && bau.fase != Fase.Fora)
                bau.LiberarJogador();
        }
    }

    private void Awake()
    {
        if (scooby == null)
        {
            GameObject encontrado = GameObject.Find("Scooby");
            if (encontrado != null) scooby = encontrado.transform;
        }
        if (maria == null) maria = FindFirstObjectByType<MariaAI>();
        if (scooby != null)
        {
            controlador = scooby.GetComponent<CharacterController>();
            cameraJogador = scooby.GetComponentInChildren<Camera>(true);
        }
        // As referencias precisam pertencer a ESTE baú, jamais a outro baú da cena.
        if (tampaPivo == null || !tampaPivo.IsChildOf(transform))
            tampaPivo = ProcurarFilho("Tampa_Pivo_Dobradiça");
        if (pontoInterior == null || !pontoInterior.IsChildOf(transform))
            pontoInterior = ProcurarFilho("Scooby_Dentro");
        if (pontoSaida == null || !pontoSaida.IsChildOf(transform))
            pontoSaida = ProcurarFilho("Scooby_Saida");

        PrepararTampa();
        AtualizarCollidersProprios();
        if (!Todos.Contains(this)) Todos.Add(this);
    }

    // Ao duplicar um objeto no Editor, ou reativar um objeto na Hierarchy,
    // o novo baú precisa fazer parte da lista de interações.
    private void OnEnable()
    {
        if (!Todos.Contains(this)) Todos.Add(this);
        AtualizarCollidersProprios();
    }

    private void AtualizarCollidersProprios()
    {
        collidersProprios = GetComponentsInChildren<Collider>(true);
    }

    private Transform ProcurarFilho(string nome)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t != transform && t.name == nome) return t;
        return null;
    }

    // Todas as coordenadas (interior, saida, entrada, camera, IA) sao
    // calculadas no referencial LOCAL da raiz, inclusive a 90/180/270 graus.
    // TransformPoint aplica corretamente a hierarquia e a escala da Unity;
    // nao precisamos simular o giro usando Quaternion em coordenadas de mundo.
    private Vector3 OrigemAtual()
    {
        return transform.position;
    }

    private Quaternion RotacaoAtual()
    {
        return transform.rotation;
    }

    private Vector3 PontoNoBau(Vector3 local)
    {
        return transform.TransformPoint(local);
    }

    private Vector3 PontoInteriorAtual()
    {
        GeometriaBau g;
        return MedirGeometria(out g) ? PontoInteriorMedido(g) : transform.position;
    }

    private Vector3 PontoSaidaAtual()
    {
        GeometriaBau g;
        Vector3 destino;
        FaceBau face;
        return MedirGeometria(out g) && TentarSaida(g, out destino, out face) ? destino : transform.position;
    }

    private void PrepararTampa()
    {
        pecasTampa.Clear();
        tampaRigValido = false;
        if (tampaPivo == null) return;

        // A chapa define a posicao real da borda traseira. Nao use o pivot
        // serializado: em clones redimensionados ele pode ter ficado longe.
        Transform chapa = tampaPivo.Find("Tampa_Madeira");
        if (chapa == null)
        {
            foreach (Transform candidato in tampaPivo.GetComponentsInChildren<Transform>(true))
                if (candidato.name == "Tampa_Madeira") { chapa = candidato; break; }
        }
        Bounds b;
        if (chapa == null || !BoundsParteLocal(transform, chapa, out b) ||
            b.size.x <= 0.001f || b.size.z <= 0.001f)
        {
            Debug.LogWarning("Baú sem Tampa_Madeira válida; tampa não será animada para evitar deslocamentos.", this);
            return;
        }

        // Na geometria da Etapa 31, +Z aponta para a TRASEIRA.
        // Escolher a borda real garante um eixo fixo mesmo que o baú tenha
        // sido escalado (0.3x, 0.5x, 2x etc.) ou girado em Y.
        eixoTraseiroLocal = new Vector3(b.center.x, b.center.y, b.max.z);

        // Guardamos todos os componentes diretos da tampa (madeira, ferragens,
        // fechadura e enfeites), sem recriar ou reparentar nenhum objeto.
        for (int i = 0; i < tampaPivo.childCount; i++)
        {
            Transform parte = tampaPivo.GetChild(i);
            if (parte == null) continue;
            pecasTampa.Add(new PecaTampa
            {
                parte = parte,
                posicaoFechadaNaRaiz = transform.InverseTransformPoint(parte.position),
                rotacaoFechadaNaRaiz = Quaternion.Inverse(transform.rotation) * parte.rotation,
                posicaoLocalOriginal = parte.localPosition,
                rotacaoLocalOriginal = parte.localRotation
            });
        }
        if (pecasTampa.Count == 0) return;
        anguloAtual = 0f;
        tampaAberta = false;
        tampaRigValido = true;
    }

    private void Update()
    {
        AnimarTampa();
        float alvoEscuro = 0f;
        if (escurecerQuandoFechado)
        {
            if (fase == Fase.Entrando || fase == Fase.Saindo) alvoEscuro = 0.85f;
            else if (fase == Fase.Dentro)
                alvoEscuro = tampaAberta ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 78f, anguloAtual)) : 1f;
        }
        opacidadeEscuro = Mathf.MoveTowards(opacidadeEscuro, alvoEscuro,
            Mathf.Max(5f, velocidadeEscurecimento) * Time.deltaTime);
        if (scooby == null || tampaPivo == null || !tampaRigValido) return;
        // A Maria pode ter capturado Scooby antes desta Update (mesmo frame).
        // Nunca deixar uma coroutine de entrada/saida controlar o jogador capturado.
        if (maria != null && maria.CapturouScooby)
        {
            if (fase != Fase.Fora) LiberarJogador();
            return;
        }

        GeometriaBau g;
        if (!MedirGeometria(out g))
        {
            if (!geometriaAvisada) { Debug.LogWarning("Bau sem corpo completo, impossível medir: " + name, this); geometriaAvisada = true; }
            return;
        }
        if (fase == Fase.Dentro && Vector3.Distance(scooby.position, PontoInteriorMedido(g)) >
            Mathf.Max(1.5f, transform.TransformVector(g.exterior.size).magnitude * 2f))
        {
            LiberarJogador();
            return;
        }
        if (fase == Fase.Entrando || fase == Fase.Saindo) return;

        bool teclaF = TeclaF();
        bool teclaEspaco = TeclaEspaco();
        if (!teclaF && !teclaEspaco) return;

        if (fase == Fase.Dentro)
        {
            if (teclaF)
            {
                tampaAberta = !tampaAberta;
                if (tampaAberta) { anguloOlharHorizontal = 0f; anguloOlharVertical = -8f; }
                // Espiar nao muda o fato de que Scooby ainda esta DENTRO.
                // Maria continua investigando e patrulhando, mas nao captura
                // um personagem cuja locomocao permanece pausada no bau.
                NotificarMaria(true);
                Avisar(tampaAberta ? "Tampa aberta: mouse para olhar. Espaco para sair." :
                    "Escondido! Aguarde a Maria patrulhar.");
            }
            else if (teclaEspaco)
            {
                if (!tampaAberta) Avisar("Abra a tampa com F antes de sair.");
                else if (anguloAtual < anguloAbertura - 10f) Avisar("Aguarde a tampa abrir totalmente.");
                else IniciarSaida();
            }
            return;
        }

        if (maria != null && maria.CapturouScooby) return;
        if (ocupadoGlobal != null || MaisProximo() != this) return;
        if (teclaF)
        {
            tampaAberta = !tampaAberta;
            Avisar(tampaAberta ? "Bau abrindo: Espaco para entrar." : "Bau fechado.");
        }
        else if (teclaEspaco && tampaAberta)
        {
            if (anguloAtual < anguloAbertura - 10f) Avisar("Aguarde a tampa abrir totalmente.");
            else StartCoroutine(Entrar());
        }
    }

    private void LateUpdate()
    {
        if (!centralizarCameraNoInterior || cameraJogador == null || fase != Fase.Dentro) return;
        GeometriaBau g;
        if (!MedirGeometria(out g)) return;

        // Centro real entre as paredes, nao deslocamento fixo da Etapa 31.
        float y;
        if (tampaAberta)
        {
            Vector2 mouse = DeltaMouse();
            anguloOlharHorizontal = Mathf.Clamp(anguloOlharHorizontal + mouse.x * sensibilidadeVisaoDentro * 0.11f,
                -anguloMaximoOlharLateral, anguloMaximoOlharLateral);
            anguloOlharVertical = Mathf.Clamp(anguloOlharVertical - mouse.y * sensibilidadeVisaoDentro * 0.11f, -48f, 14f);
            // Olhos na abertura da caixa: aplicavel tambem a um bau muito pequeno.
            y = g.bordaY + MetrosEmLocal(0.018f, Vector3.up);
        }
        else
        {
            y = Mathf.Lerp(g.pisoInternoY, g.bordaY, Mathf.Clamp01(alturaOlhosDentro));
        }
        cameraJogador.transform.position = transform.TransformPoint(new Vector3(g.CentroX, y, g.CentroZ));
        cameraJogador.transform.rotation = RotacaoAtual() *
            Quaternion.Euler(tampaAberta ? anguloOlharVertical : -8f,
                180f + (tampaAberta ? anguloOlharHorizontal : 0f), 0f);
    }

    private static Vector2 DeltaMouse()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return new Vector2(Input.GetAxisRaw("Mouse X") * 10f, Input.GetAxisRaw("Mouse Y") * 10f);
#else
        return Vector2.zero;
#endif
    }

    private void AnimarTampa()
    {
        if (!tampaRigValido) return;
        float alvo = tampaAberta ? Mathf.Clamp(anguloAbertura, 85f, 105f) : 0f;
        anguloAtual = Mathf.MoveTowards(anguloAtual, alvo,
            Mathf.Clamp(velocidadeTampaGraus, 20f, 110f) * Time.deltaTime);

        // Giro calculado sempre a partir da POSE FECHADA: nao acumula erros,
        // nao afasta o eixo e nao depende da escala ou da posicao do pivot antigo.
        Quaternion rotacao = Quaternion.AngleAxis(anguloAtual, Vector3.right);
        bool fechada = anguloAtual <= 0.0001f;
        foreach (PecaTampa p in pecasTampa)
        {
            if (p.parte == null) continue;
            if (fechada)
            {
                // Restauracao exata da pose original quando fechada.
                p.parte.localPosition = p.posicaoLocalOriginal;
                p.parte.localRotation = p.rotacaoLocalOriginal;
            }
            else
            {
                Vector3 posicao = eixoTraseiroLocal +
                    rotacao * (p.posicaoFechadaNaRaiz - eixoTraseiroLocal);
                p.parte.position = transform.TransformPoint(posicao);
                p.parte.rotation = transform.rotation * rotacao * p.rotacaoFechadaNaRaiz;
            }
        }

        if (collidersTampa != null)
            foreach (Collider col in collidersTampa)
                if (col != null)
                    col.enabled = fechada && fase == Fase.Fora;
    }

    private IEnumerator Entrar()
    {
        if (scooby == null || ocupadoGlobal != null || fase != Fase.Fora ||
            (maria != null && maria.CapturouScooby)) yield break;
        GeometriaBau g;
        if (!MedirGeometria(out g)) { Avisar("Nao foi possivel medir o interior deste bau."); yield break; }

        ocupadoGlobal = this;
        fase = Fase.Entrando;
        // A protecao comeca ANTES de desabilitar os componentes de locomocao;
        // caso contrario a Maria pode capturar durante a animacao de entrada.
        NotificarMaria(true);
        rotacaoScoobyAntes = scooby.rotation;
        faceEntrada = FaceMaisProxima(g, scooby.position);
        PausarMovimento();
        float tempo = Mathf.Max(0.25f, duracaoEntrada);
        Vector3 acimaFora = transform.TransformPoint(PosicaoSobreBordaLocal(g, faceEntrada, true));
        Vector3 acimaDentro = transform.TransformPoint(PosicaoSobreBordaLocal(g, faceEntrada, false));
        Vector3 dentro = PontoInteriorMedido(g);

        // Em baus menores do que o personagem, ocultamos o modelo desde o inicio:
        // a posicao virtual de esconderijo continua valida e nao atravessa o teto.
        bool pequeno = controlador != null &&
            (transform.TransformVector(Vector3.up * g.exterior.size.y).magnitude < controlador.height * 0.8f ||
             transform.TransformVector(Vector3.right * g.exterior.size.x).magnitude < controlador.radius * 2.4f);
        if (pequeno) OcultarModeloJogador(true);
        Vector3 direcao = acimaDentro - acimaFora;
        direcao.y = 0f;
        if (direcao.sqrMagnitude > 0.001f) scooby.rotation = Quaternion.LookRotation(direcao, Vector3.up);
        yield return MoverRaiz(scooby.position, acimaFora, tempo * 0.43f);
        yield return MoverRaiz(acimaFora, acimaDentro, tempo * 0.22f);
        yield return MoverRaiz(acimaDentro, dentro, tempo * 0.35f);
        if (scooby == null) yield break;
        scooby.position = dentro;
        OcultarModeloJogador(pequeno);
        fase = Fase.Dentro;
        anguloOlharHorizontal = 0f;
        anguloOlharVertical = -8f;
        if (fecharAutomaticamenteAoEntrar)
        {
            tampaAberta = false;
            NotificarMaria(true);
            opacidadeEscuro = 1f;
            Avisar("Escondido dentro do bau! F abre para espiar; Espaco sai com a tampa aberta.");
        }
        else Avisar("Dentro do bau! F fecha a tampa para se esconder.");
    }

    private void IniciarSaida()
    {
        if (fase != Fase.Dentro) return;
        GeometriaBau g;
        if (!MedirGeometria(out g)) { Avisar("Interior do bau invalido. Saida cancelada."); return; }
        Vector3 destino;
        FaceBau face;
        if (!TentarSaida(g, out destino, out face))
        {
            Avisar("Saida bloqueada ou sem piso. Abra espaco ao redor do bau.");
            return;
        }
        StartCoroutine(Sair(destino, face));
    }

    private IEnumerator Sair(Vector3 destino, FaceBau face)
    {
        GeometriaBau g;
        if (!MedirGeometria(out g)) yield break;
        fase = Fase.Saindo;
        // Manter a protecao enquanto o Scooby ainda nao terminou a saida.
        // Ao concluir, a Maria volta a detectar normalmente.
        Vector3 dentro = scooby.position;
        Vector3 acimaInterior = transform.TransformPoint(PosicaoSobreBordaLocal(g, face, false));
        Vector3 acimaExterior = transform.TransformPoint(PosicaoSobreBordaLocal(g, face, true));
        float tempo = Mathf.Max(0.25f, duracaoEntrada);
        // Manter o modelo oculto durante a passagem evita clipping em baus pequenos.
        yield return MoverRaiz(dentro, acimaInterior, tempo * 0.35f);
        yield return MoverRaiz(acimaInterior, acimaExterior, tempo * 0.20f);
        yield return MoverRaiz(acimaExterior, destino, tempo * 0.45f);
        if (scooby == null) yield break;
        scooby.position = destino;
        scooby.rotation = rotacaoScoobyAntes;
        fase = Fase.Fora;
        ocupadoGlobal = null;
        RestaurarMovimento();
        tampaAberta = false;
        opacidadeEscuro = 0f;
        NotificarMaria(false);
        Avisar("Scooby saiu do bau. Tampa fechando automaticamente.");
    }

    private IEnumerator MoverRaiz(Vector3 de, Vector3 ate, float duracao)
    {
        float t = 0f;
        duracao = Mathf.Max(0.02f, duracao);
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / duracao);
            float suave = t * t * (3f - 2f * t);
            if (scooby != null) scooby.position = Vector3.LerpUnclamped(de, ate, suave);
            yield return null;
        }
    }

    private void PausarMovimento()
    {
        controlador = scooby.GetComponent<CharacterController>();
        controladorEstavaAtivo = controlador != null && controlador.enabled;
        comportamentosPausados.Clear();
        cameraJogador = scooby.GetComponentInChildren<Camera>(true);
        if (cameraJogador != null)
        {
            cameraPosicaoLocalAntiga = cameraJogador.transform.localPosition;
            cameraRotacaoLocalAntiga = cameraJogador.transform.localRotation;
            cameraPosicaoSalva = true;
            planoCameraAnterior = cameraJogador.nearClipPlane;
            planoCameraSalvo = true;
            cameraJogador.nearClipPlane = Mathf.Min(cameraJogador.nearClipPlane, 0.012f);
        }

        string[] componentesPausar =
        {
            "ScoobyController", "ScoobyEscalada", "ScoobyPendurar", "ScoobyMordida",
            "ScoobyCameraEffects", "ScoobyCameraImersao"
        };
        foreach (Behaviour comportamento in scooby.GetComponentsInChildren<Behaviour>(true))
        {
            if (comportamento == null) continue;
            if (Array.IndexOf(componentesPausar, comportamento.GetType().Name) < 0) continue;
            comportamentosPausados[comportamento] = comportamento.enabled;
            comportamento.enabled = false;
        }
        if (controlador != null) controlador.enabled = false;
    }

    private void RestaurarMovimento()
    {
        if (scooby == null) return;
        MostrarModeloJogador();
        if (cameraJogador != null && cameraPosicaoSalva)
        {
            cameraJogador.transform.localPosition = cameraPosicaoLocalAntiga;
            cameraJogador.transform.localRotation = cameraRotacaoLocalAntiga;
            cameraPosicaoSalva = false;
            if (planoCameraSalvo) cameraJogador.nearClipPlane = planoCameraAnterior;
            planoCameraSalvo = false;
        }
        if (controlador != null) controlador.enabled = controladorEstavaAtivo;
        foreach (KeyValuePair<Behaviour, bool> item in comportamentosPausados)
            if (item.Key != null) item.Key.enabled = item.Value;
        comportamentosPausados.Clear();
    }

    private void OcultarModeloJogador(bool forcar = false)
    {
        if ((!ocultarModeloScoobyEnquantoDentro && !forcar) || scooby == null) return;
        // Nao salvar novamente o estado de renderers ja ocultos.
        if (renderersJogador.Count > 0) return;
        foreach (Renderer renderer in scooby.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            renderersJogador[renderer] = renderer.enabled;
            renderer.enabled = false;
        }
    }

    private void MostrarModeloJogador()
    {
        foreach (KeyValuePair<Renderer, bool> item in renderersJogador)
            if (item.Key != null) item.Key.enabled = item.Value;
        renderersJogador.Clear();
    }

    private bool SaidaLivre(Vector3 ponto)
    {
        float raio = controlador != null ? Mathf.Max(0.15f, controlador.radius * 0.85f) : 0.19f;
        float altura = controlador != null ? Mathf.Max(0.50f, controlador.height) : 0.65f;
        Vector3 a = ponto + Vector3.up * (raio + 0.08f);
        Vector3 b = ponto + Vector3.up * (altura - raio + 0.04f);
        Collider[] achados = Physics.OverlapCapsule(a, b, raio, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider hit in achados)
        {
            if (hit == null || hit.transform == scooby || hit.transform.IsChildOf(scooby)) continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.bounds.max.y <= ponto.y + 0.09f) continue;
            return false;
        }
        return true;
    }

    // Medir a distância até a COLISÃO VISUAL REAL do baú permite interagir
    // com cópias menores, giradas ou com pivô distante do corpo.
    // Não altera Collider, Transform, geometria ou física.
    private float DistanciaSqrAteBau()
    {
        if (scooby == null) return float.PositiveInfinity;

        if (collidersProprios == null || collidersProprios.Length == 0)
            AtualizarCollidersProprios();

        Vector3 origem = scooby.position + Vector3.up * 0.27f;
        float menor = float.PositiveInfinity;
        if (collidersProprios != null)
        {
            foreach (Collider c in collidersProprios)
            {
                if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                // Evita englobar colliders de outro baú eventualmente aninhado.
                BauTesouroEsconderijo dono = c.GetComponentInParent<BauTesouroEsconderijo>();
                if (dono != this) continue;
                Vector3 ponto = c.ClosestPoint(origem);
                float d = (origem - ponto).sqrMagnitude;
                if (d < menor) menor = d;
            }
        }

        if (!float.IsPositiveInfinity(menor)) return menor;

        // Compatibilidade com baus antigos sem Collider: usar os limites medidos.
        GeometriaBau g;
        if (!MedirGeometria(out g)) return float.PositiveInfinity;
        Vector3 local = transform.InverseTransformPoint(scooby.position);
        Vector3 limiteLocal = new Vector3(
            Mathf.Clamp(local.x, g.exterior.min.x, g.exterior.max.x),
            Mathf.Clamp(local.y, g.exterior.min.y, g.exterior.max.y),
            Mathf.Clamp(local.z, g.exterior.min.z, g.exterior.max.z));
        return (scooby.position - transform.TransformPoint(limiteLocal)).sqrMagnitude;
    }

    private bool AoAlcance()
    {
        return scooby != null && DistanciaSqrAteBau() <= alcanceInteracao * alcanceInteracao;
    }

    private BauTesouroEsconderijo MaisProximo()
    {
        BauTesouroEsconderijo melhor = null;
        float distancia = float.PositiveInfinity;
        foreach (BauTesouroEsconderijo bau in Todos)
        {
            if (bau == null || !bau.isActiveAndEnabled || bau.scooby == null) continue;
            float d = bau.DistanciaSqrAteBau();
            if (d > bau.alcanceInteracao * bau.alcanceInteracao) continue;
            if (d < distancia) { distancia = d; melhor = bau; }
        }
        return melhor;
    }

    private void NotificarMaria(bool escondido)
    {
        if (escondidoNotificado == escondido) return;
        escondidoNotificado = escondido;
        if (maria != null) maria.DefinirScoobyEscondidoEmBau(escondido, OrigemAtual());
    }

    private void LiberarJogador()
    {
        StopAllCoroutines();
        NotificarMaria(false);
        fase = Fase.Fora;
        tampaAberta = false;
        if (ocupadoGlobal == this) ocupadoGlobal = null;
        RestaurarMovimento();
        opacidadeEscuro = 0f;
        aviso = null;
        avisoAte = 0f;
        // Fecha a tampa imediatamente durante respawn; nao muda as pecas do bau.
        AnimarTampa();
    }

    private void OnDisable()
    {
        if (Application.isPlaying && ocupadoGlobal == this) LiberarJogador();
        Todos.Remove(this);
    }

    private void OnDestroy()
    {
        if (Application.isPlaying && ocupadoGlobal == this) LiberarJogador();
        Todos.Remove(this);
    }

    private static bool TeclaF()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.F);
#else
        return false;
#endif
    }

    private static bool TeclaEspaco()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }

    private void Avisar(string mensagem)
    {
        aviso = mensagem;
        avisoAte = Time.time + 2.7f;
    }

    private void OnGUI()
    {

        if (fase != Fase.Fora && escurecerQuandoFechado && opacidadeEscuro > 0.001f)
        {
            // Preto absoluto com tampa fechada. A interface do esconderijo
            // e desenhada depois, para lembrar como abrir e sair.
            Color corAnterior = GUI.color;
            int profundidadeAnterior = GUI.depth;
            GUI.depth = -30000;
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(opacidadeEscuro));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = corAnterior;
            GUI.depth = profundidadeAnterior;
        }
        if (!mostrarInstrucoes || scooby == null) return;
        int profundidadeTextoAnterior = GUI.depth;
        if (fase == Fase.Dentro) GUI.depth = -30001;
        string mensagem = null;
        if (fase == Fase.Dentro)
        {
            if (tampaAberta) mensagem = "BAU ABERTO - mova o mouse para olhar | [F] fechar | [Espaco] sair";
            else
            {
                bool patrulha = maria != null && maria.estadoAtual == MariaAI.EstadoMaria.Patrulhando;
                mensagem = patrulha
                    ? "ESCONDIDO - Maria voltou a patrulhar. [F] abrir o bau"
                    : "ESCONDIDO - aguarde a Maria voltar a patrulhar. [F] abrir";
            }
        }
        else if (fase == Fase.Entrando) mensagem = "Scooby esta pulando para DENTRO do bau...";
        else if (fase == Fase.Saindo) mensagem = "Scooby saindo do bau...";
        else if (fase == Fase.Fora && ocupadoGlobal == null && MaisProximo() == this)
            mensagem = tampaAberta ? "BAU ABERTO - [Espaco] entrar  |  [F] fechar" : "BAU DE TESOURO - [F] abrir tampa";
        if (mensagem == null && Time.time < avisoAte) mensagem = aviso;
        if (mensagem == null)
        {
            GUI.depth = profundidadeTextoAnterior;
            return;
        }
        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.025f, 18f, 28f));
        estilo.wordWrap = true;
        estilo.alignment = TextAnchor.MiddleCenter;
        float largura = Mathf.Min(980f, Screen.width - 24f);
        SRV274Relay_ECA7E65ED3D4.Box("SRV274Relay_ECA7E65ED3D4_0", new Rect((Screen.width - largura) * 0.5f, Screen.height - 164f,
            largura, 70f), mensagem, estilo);
        GUI.depth = profundidadeTextoAnterior;
    }
}

// SR_V274_RELAY | backup em OnGUIBridgeV274/ScriptBackups
internal static class SRV274Relay_ECA7E65ED3D4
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

