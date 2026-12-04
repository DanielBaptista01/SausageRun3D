using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Etapa 32B: pendurada MANUAL por Q sobre a borda OU DURANTE O SALTO
/// perto de uma borda alcancavel. Nunca agarra automaticamente.
/// Preserva os quatro lados, cantos e transferencias da Etapa 29.
///
/// Fontes de superficies: BordaPenduravel e colliders registrados em ScoobyEscalada.
/// BoxColliders verticais: contorno exato de retangulo com cantos arredondados,
/// inclusive se o objeto estiver rotacionado em Y.
/// Outros colliders: acompanha a superficie usando Collider.ClosestPoint.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(ScoobyController))]
[DefaultExecutionOrder(110)]
public sealed class ScoobyPendurar : MonoBehaviour
{
    [Header("Pendurada manual (Q)")]
    [SerializeField, Range(.25f, 1.50f)] private float distanciaMaximaParaDescer = 1.05f;
    [SerializeField, Range(.12f, .65f)] private float duracaoDescida = .26f;
    [Header("Agarrar durante o salto (tambem manual)")]
    [SerializeField, Range(.10f, .65f)] private float janelaComandoQ = .42f;
    [SerializeField, Range(.45f, 1.20f)] private float alcanceLateralNoAr = .98f;
    [SerializeField, Range(.05f, .30f)] private float toleranciaAcimaDaBorda = .18f;

    [SerializeField, Min(.15f)] private float distanciaPadrao = .75f;
    [SerializeField, Range(.08f, 1.3f)] private float alturaMinimaBordaAcimaDosPes = .15f;
    [SerializeField, Range(.35f, 2.0f)] private float alturaMaximaBordaAcimaDosPes = 1.12f;
    [SerializeField, Range(.15f, .65f)] private float quantoAbaixoDoTopoPendurado = .36f;
    [SerializeField, Range(.02f, .3f)] private float afastamentoExtra = .075f;
    [SerializeField, Range(-1f, 1f)] private float olharMinimoParaBorda = .15f;

    [Header("Enquanto pendurado")]
    [SerializeField, Range(.2f, 2.5f)] private float velocidadeLateral = 1.0f;
    [SerializeField, Range(.15f, 1f)] private float duracaoSubida = .40f;
    [SerializeField, Range(0f, .25f)] private float arcoSubida = .055f;
    [SerializeField, Range(0f, 1f)] private float atrasoParaNovoAgarre = .35f;

    [Header("Cantos e transferencias")]
    [SerializeField, Range(.05f, .35f)] private float margemDaPonta = .14f;
    [SerializeField, Range(.08f, .60f)] private float alturaArcoTransferencia = .15f;
    [SerializeField, Range(.10f, .70f)] private float duracaoTransferencia = .28f;
    [SerializeField, Range(.015f, .12f)] private float passoMaximoNoContorno = .045f;

    [Header("Compatibilidade")]
    [SerializeField] private bool usarObjetosExtrasDaEscalada = true;
    [SerializeField] private bool mostrarDicas = true;
    [SerializeField] private bool alinharOlharComFace = true;

    private CharacterController cc;
    private ScoobyController movimento;
    private ScoobyEscalada escalada;
    private readonly List<Collider> candidatos = new List<Collider>();
    private readonly Dictionary<Collider, BordaPenduravel> marcadores = new Dictionary<Collider, BordaPenduravel>();

    private Collider superficieAtual;
    private BordaPenduravel bordaAtual;
    private Vector3 normalFace = Vector3.forward;
    private float alturaTopo;
    private float parametroContorno;
    private bool contornoDeCaixa;
    private bool pendurado;
    private bool subindo;
    private bool transferindo;
    private float ultimoChaoY;
    private float alturaInicioSalto;
    private bool estavaNoChao = true;
    private float proximoAgarre;
    private float comandoQAte = -1f;
    private float ultimaAlturaApoiando;
    private float proximaBusca;
    private Coroutine animacao;

    public bool EstaPendurado { get { return pendurado || subindo || transferindo; } }

    private struct ContornoCaixa
    {
        public Vector3 centro;
        public Vector3 eixoX;
        public Vector3 eixoZ;
        public float meioX;
        public float meioZ;
        public float raio;

        public float Comprimento
        {
            get { return 4f * (meioX + meioZ) + 2f * Mathf.PI * raio; }
        }

        public void Avaliar(float s, out Vector3 ponto, out Vector3 normal)
        {
            float perimetro = Comprimento;
            s = Mathf.Repeat(s, perimetro);
            float x;
            float z;
            float nx;
            float nz;
            float arco = .5f * Mathf.PI * raio;
            float trecho = 2f * meioZ;

            // Face +X: avanca em +Z.
            if (s < trecho)
            {
                x = meioX + raio; z = -meioZ + s; nx = 1f; nz = 0f;
            }
            else
            {
                s -= trecho;
                if (s < arco)
                {
                    float a = s / raio;
                    nx = Mathf.Cos(a); nz = Mathf.Sin(a);
                    x = meioX + raio * nx; z = meioZ + raio * nz;
                }
                else
                {
                    s -= arco;
                    trecho = 2f * meioX;
                    // Face +Z: avanca em -X.
                    if (s < trecho)
                    {
                        x = meioX - s; z = meioZ + raio; nx = 0f; nz = 1f;
                    }
                    else
                    {
                        s -= trecho;
                        if (s < arco)
                        {
                            float a = .5f * Mathf.PI + s / raio;
                            nx = Mathf.Cos(a); nz = Mathf.Sin(a);
                            x = -meioX + raio * nx; z = meioZ + raio * nz;
                        }
                        else
                        {
                            s -= arco;
                            trecho = 2f * meioZ;
                            // Face -X: avanca em -Z.
                            if (s < trecho)
                            {
                                x = -meioX - raio; z = meioZ - s; nx = -1f; nz = 0f;
                            }
                            else
                            {
                                s -= trecho;
                                if (s < arco)
                                {
                                    float a = Mathf.PI + s / raio;
                                    nx = Mathf.Cos(a); nz = Mathf.Sin(a);
                                    x = -meioX + raio * nx; z = -meioZ + raio * nz;
                                }
                                else
                                {
                                    s -= arco;
                                    trecho = 2f * meioX;
                                    if (s < trecho)
                                    {
                                        x = -meioX + s; z = -meioZ - raio; nx = 0f; nz = -1f;
                                    }
                                    else
                                    {
                                        s -= trecho;
                                        float a = 1.5f * Mathf.PI + s / raio;
                                        nx = Mathf.Cos(a); nz = Mathf.Sin(a);
                                        x = meioX + raio * nx; z = -meioZ + raio * nz;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            ponto = centro + eixoX * x + eixoZ * z;
            normal = (eixoX * nx + eixoZ * nz).normalized;
        }
    }

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        movimento = GetComponent<ScoobyController>();
        escalada = GetComponent<ScoobyEscalada>();
        ultimoChaoY = transform.position.y;
        alturaInicioSalto = ultimoChaoY;
        ultimaAlturaApoiando = ultimoChaoY;
        AtualizarSuperficies();
    }

    private void AtualizarSuperficies()
    {
        candidatos.Clear();
        marcadores.Clear();
        BordaPenduravel[] bordas = FindObjectsByType<BordaPenduravel>(FindObjectsSortMode.None);
        foreach (BordaPenduravel borda in bordas)
        {
            if (borda == null || !borda.isActiveAndEnabled || borda.Caixa == null) continue;
            AdicionarSuperficie(borda.Caixa, borda);
        }

        if (usarObjetosExtrasDaEscalada && escalada != null)
        {
            Collider[] extras = escalada.ObjetosEscalaveisExtras;
            if (extras != null)
                foreach (Collider c in extras) AdicionarSuperficie(c, null);
        }
        proximaBusca = Time.time + 1.5f;
    }

    private void AdicionarSuperficie(Collider col, BordaPenduravel marca)
    {
        if (col == null || col == cc || !col.enabled || col.isTrigger) return;
        if (!candidatos.Contains(col)) candidatos.Add(col);
        if (marca != null) marcadores[col] = marca;
    }

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        if (teclado == null) return;
        if (!pendurado)
        {
            // Q aciona a mecanica; aproximar-se de uma borda NUNCA agarra sozinho.
            // O curto buffer permite apertar Q no inicio ou perto do apice do salto.
            if (teclado.qKey.wasPressedThisFrame)
            {
                comandoQAte = Time.time + janelaComandoQ;
                AtualizarSuperficies();
            }
            if (cc != null && cc.enabled && cc.isGrounded)
                ultimaAlturaApoiando = transform.position.y;

            if (Time.time <= comandoQAte && Time.time >= proximoAgarre &&
                movimento != null && movimento.isActiveAndEnabled && cc != null && cc.enabled)
            {
                // Tentamos a descida proxima ao tampo mesmo quando isGrounded
                // alterna rapidamente (tampas finas, extremidade de prateleira).
                // Se Scooby estiver no ar, Q ainda pode pegar a borda no salto.
                if (TentarDescerDaBorda()) comandoQAte = -1f;
                else if (!cc.isGrounded && TentarAgarrarDuranteSalto()) comandoQAte = -1f;
            }
            return;
        }
        if (subindo || transferindo) return;
        if (!movimento.isActiveAndEnabled) { Soltar(false); return; }

        if (teclado.sKey.wasPressedThisFrame)
        {
            Soltar(true);
            return;
        }

        float eixo = (teclado.dKey.isPressed ? 1f : 0f) - (teclado.aKey.isPressed ? 1f : 0f);
        if (Mathf.Abs(eixo) > .1f)
            PercorrerContorno(eixo * velocidadeLateral * Time.deltaTime);

        // Transferencia opcional para OUTRO objeto, mantendo a compatibilidade da Etapa 11.
        // Para contornar cantos DO MESMO objeto basta manter A/D, sem Espaco.
        if (teclado.spaceKey.wasPressedThisFrame)
        {
            int direcao = teclado.dKey.isPressed ? 1 : teclado.aKey.isPressed ? -1 : 0;
            if (direcao != 0 && TentarTransferirEntreObjetos(direcao)) return;
        }

        if (teclado.wKey.wasPressedThisFrame) TentarSubir();
    }

    /// <summary>Sem varredura automatica: so ha busca de bordas enquanto Q esta no buffer.</summary>
    private void LateUpdate() { }

    /// <summary>Q no ar: busca apenas superficies marcadas como penduraveis/escalaveis.</summary>
    private bool TentarAgarrarDuranteSalto()
    {
        if (cc == null || cc.isGrounded || cc.enabled == false) return false;
        if (candidatos.Count == 0 || Time.time >= proximaBusca) AtualizarSuperficies();

        Collider melhor = null;
        BordaPenduravel melhorMarca = null;
        Vector3 melhorPos = Vector3.zero;
        Vector3 melhorNormal = Vector3.zero;
        float melhorTopo = 0f, melhorS = 0f;
        bool melhorCaixa = false;
        float menorNota = float.PositiveInfinity;
        foreach (Collider col in candidatos)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            BordaPenduravel marca;
            marcadores.TryGetValue(col, out marca);
            if (marca != null && (!marca.isActiveAndEnabled ||
                ultimaAlturaApoiando + .02f < marca.alturaMinimaOrigem)) continue;

            Vector3 pos, normal;
            float topo, parametro;
            bool caixa;
            if (!TentarAcharAgarre(col, marca, out pos, out normal,
                out topo, out parametro, out caixa)) continue;

            float distancia = DistanciaHorizontal(transform.position, pos);
            if (distancia > alcanceLateralNoAr) continue;
            float nota = distancia + Mathf.Abs(topo - transform.position.y) * .10f;
            if (nota >= menorNota) continue;
            menorNota = nota; melhor = col; melhorMarca = marca; melhorPos = pos;
            melhorNormal = normal; melhorTopo = topo; melhorS = parametro; melhorCaixa = caixa;
        }
        if (melhor == null) return false;
        Agarrar(melhor, melhorMarca, melhorPos, melhorNormal,
            melhorTopo, melhorS, melhorCaixa);
        return true;
    }

    /// <summary>
    /// Pressionar Q quando apoiado no TOPO de uma superficie penduravel.
    /// A descida so e permitida perto de uma borda e se houver espaco no exterior.
    /// </summary>
    private bool TentarDescerDaBorda()
    {
        if (cc == null || !cc.enabled) return false;
        if (candidatos.Count == 0 || Time.time >= proximaBusca) AtualizarSuperficies();

        // Antes: um raycast vertical de somente 0.55m precisava atingir
        // EXATAMENTE o Collider registrado. Na beirada, ele acertava o piso
        // ou um suporte, mesmo Scooby estando sobre o tampo penduravel.
        // Agora a busca usa a borda REAL de cada collider marcado.
        Collider melhor = null;
        BordaPenduravel marcaMelhor = null;
        Vector3 melhorPos = Vector3.zero;
        Vector3 melhorNormal = Vector3.zero;
        float melhorTopo = 0f, melhorParametro = 0f;
        bool melhorCaixa = false;
        float menorNota = float.PositiveInfinity;
        float pesY = transform.position.y;

        foreach (Collider col in candidatos)
        {
            if (col == null || col == cc || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            BordaPenduravel marca;
            marcadores.TryGetValue(col, out marca);
            if (marca != null && (!marca.isActiveAndEnabled ||
                ultimaAlturaApoiando + .03f < marca.alturaMinimaOrigem)) continue;

            Vector3 pos, normal;
            float topo, parametro = 0f;
            bool caixa = false;
            ContornoCaixa contorno;
            Bounds bounds = col.bounds;

            if (col is BoxCollider && ObterContornoCaixa((BoxCollider)col, out contorno))
            {
                BoxCollider box = (BoxCollider)col;
                Vector3 local = box.transform.InverseTransformPoint(transform.position) - box.center;
                // Estar sobre (ou ligeiramente alem) da borda do proprio
                // objeto; nao puxar Scooby de um movel em outra posicao.
                float folgaX = .18f / Mathf.Max(.001f, Mathf.Abs(box.transform.lossyScale.x));
                float folgaZ = .18f / Mathf.Max(.001f, Mathf.Abs(box.transform.lossyScale.z));
                if (Mathf.Abs(local.x) > box.size.x * .5f + folgaX ||
                    Mathf.Abs(local.z) > box.size.z * .5f + folgaZ) continue;

                topo = bounds.max.y;
                parametro = ParametroMaisProximo(contorno, transform.position);
                Vector3 borda;
                contorno.Avaliar(parametro, out borda, out normal);
                pos = new Vector3(borda.x, topo - quantoAbaixoDoTopoPendurado, borda.z);
                caixa = true;
            }
            else
            {
                if (!ProjetarNaBordaGenerica(col, transform.position, transform.forward,
                    out pos, out normal, out topo)) continue;
            }

            // Descendo do tampo: os pes precisam estar no nivel da borda.
            // 0.24m permite pequenas variacoes do CharacterController.
            if (Mathf.Abs(topo - pesY) > .24f) continue;
            float distancia = DistanciaHorizontal(transform.position, pos);
            if (distancia > Mathf.Max(.98f, distanciaMaximaParaDescer)) continue;
            if (!CapsulaLivre(pos, col)) continue;

            Vector3 frente = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float alinhamento = Mathf.Max(0f, Vector3.Dot(frente, normal));
            float nota = distancia + (1f - alinhamento) * .13f;
            if (nota >= menorNota) continue;
            menorNota = nota;
            melhor = col;
            marcaMelhor = marca;
            melhorPos = pos;
            melhorNormal = normal;
            melhorTopo = topo;
            melhorParametro = parametro;
            melhorCaixa = caixa;
        }

        if (melhor == null)
        {
            // A mensagem so e mostrada por um curto tempo apos Q.
            AvisarComando("Q: chegue mais perto da borda de um tampo penduravel.");
            return false;
        }
        IniciarDescidaManual(melhor, marcaMelhor, melhorPos, melhorNormal,
            melhorTopo, melhorParametro, melhorCaixa);
        return true;
    }

    private string dicaManual;
    private float mostrarDicaAte;
    private void AvisarComando(string texto)
    {
        dicaManual = texto;
        mostrarDicaAte = Time.time + 2.5f;
    }

    private void IniciarDescidaManual(Collider col, BordaPenduravel borda,
        Vector3 destino, Vector3 normal, float topo, float parametro, bool caixa)
    {
        superficieAtual = col;
        bordaAtual = borda;
        normalFace = normal;
        alturaTopo = topo;
        parametroContorno = parametro;
        contornoDeCaixa = caixa;
        pendurado = true;
        subindo = true; // bloqueia comandos ate terminar a transicao descendente
        cc.enabled = false;
        movimento.DefinirBloqueioExterno(true);
        animacao = StartCoroutine(AnimarDescidaManual(transform.position, destino));
    }

    private IEnumerator AnimarDescidaManual(Vector3 inicio, Vector3 destino)
    {
        float duracao = Mathf.Max(.1f, duracaoDescida);
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / duracao);
            float suave = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(inicio, destino, suave);
            AlinharFace(false);
            yield return null;
        }
        transform.position = destino;
        AlinharFace(true);
        subindo = false;
        animacao = null;
    }

    private bool TentarAcharAgarre(Collider col, BordaPenduravel marca,
        out Vector3 pos, out Vector3 normal, out float topY, out float parametro, out bool isBox)
    {
        pos = Vector3.zero;
        normal = Vector3.zero;
        topY = 0f;
        parametro = 0f;
        isBox = false;
        Bounds b = col.bounds;
        // A borda deve estar perto: ampliacao moderada considera o raio
        // do CharacterController e evita exigir alinhamento milimetrico.
        float distanciaMaxima = Mathf.Min(alcanceLateralNoAr,
            Mathf.Max(distanciaPadrao, marca != null ? marca.distanciaMaxima : distanciaPadrao) + .22f);
        if (DistanciaHorizontal(transform.position, b.ClosestPoint(transform.position)) > distanciaMaxima + cc.radius + .3f)
            return false;

        ContornoCaixa caixa;
        if (col is BoxCollider && ObterContornoCaixa((BoxCollider)col, out caixa))
        {
            parametro = ParametroMaisProximo(caixa, transform.position);
            Vector3 ponto;
            caixa.Avaliar(parametro, out ponto, out normal);
            topY = b.max.y;
            pos = new Vector3(ponto.x, topY - quantoAbaixoDoTopoPendurado, ponto.z);
            isBox = true;
        }
        else
        {
            if (!ProjetarNaBordaGenerica(col, transform.position, Vector3.zero,
                out pos, out normal, out topY)) return false;
        }

        float subida = topY - transform.position.y;
        // No apice do salto, os pes podem estar brevemente acima da borda.
        if (subida < -toleranciaAcimaDaBorda || subida > alturaMaximaBordaAcimaDosPes) return false;
        if (DistanciaHorizontal(transform.position, pos) > distanciaMaxima + .12f) return false;
        // O jogador confirmou a intencao pressionando Q. Nao exigir que
        // olhe exatamente para a normal da borda durante o salto.
        if (!SemObstaculosEntre(transform.position, pos, col, topY)) return false;
        if (!CapsulaLivre(pos, col)) return false;
        return true;
    }

    private bool ObterContornoCaixa(BoxCollider box, out ContornoCaixa track)
    {
        track = new ContornoCaixa();
        if (box == null || !box.enabled) return false;
        Transform tr = box.transform;
        Vector3 vx = tr.TransformVector(new Vector3(box.size.x, 0f, 0f));
        Vector3 vz = tr.TransformVector(new Vector3(0f, 0f, box.size.z));
        Vector3 vy = tr.TransformVector(new Vector3(0f, box.size.y, 0f));
        if (vx.sqrMagnitude < .00001f || vz.sqrMagnitude < .00001f) return false;
        if (Mathf.Abs(Vector3.Dot(vx.normalized, Vector3.up)) > .15f ||
            Mathf.Abs(Vector3.Dot(vz.normalized, Vector3.up)) > .15f ||
            Vector3.Dot(vy.normalized, Vector3.up) < .92f) return false;

        Vector3 xzX = Vector3.ProjectOnPlane(vx, Vector3.up);
        Vector3 xzZ = Vector3.ProjectOnPlane(vz, Vector3.up);
        xzX.Normalize(); xzZ.Normalize();
        if (Mathf.Abs(Vector3.Dot(xzX, xzZ)) > .06f) return false;
        track.centro = tr.TransformPoint(box.center);
        track.eixoX = xzX;
        track.eixoZ = xzZ;
        track.meioX = .5f * Vector3.ProjectOnPlane(vx, Vector3.up).magnitude;
        track.meioZ = .5f * Vector3.ProjectOnPlane(vz, Vector3.up).magnitude;
        track.raio = Mathf.Max(.08f, cc.radius + afastamentoExtra);
        return true;
    }

    // Ao agarrar, escolhe um ponto no contorno REAL, nao apenas uma das quatro faces
    // de Bounds (que perde a rotacao do objeto).
    private static float ParametroMaisProximo(ContornoCaixa caixa, Vector3 jogador)
    {
        float l = caixa.Comprimento;
        float melhor = 0f;
        float menor = float.PositiveInfinity;
        const int amostras = 160;
        for (int i = 0; i < amostras; i++)
        {
            float s = l * i / amostras;
            Vector3 ponto, normal;
            caixa.Avaliar(s, out ponto, out normal);
            float d = (new Vector2(ponto.x - jogador.x, ponto.z - jogador.z)).sqrMagnitude;
            if (d < menor) { menor = d; melhor = s; }
        }
        float passo = l / amostras;
        for (int k = 0; k < 7; k++)
        {
            float melhorLocal = melhor;
            for (int i = -2; i <= 2; i++)
            {
                float s = Mathf.Repeat(melhor + passo * i * .5f, l);
                Vector3 ponto, normal;
                caixa.Avaliar(s, out ponto, out normal);
                float d = (new Vector2(ponto.x - jogador.x, ponto.z - jogador.z)).sqrMagnitude;
                if (d < menor) { menor = d; melhorLocal = s; }
            }
            melhor = melhorLocal;
            passo *= .5f;
        }
        return melhor;
    }

    // Fallback para MeshCollider/CapsuleCollider/formatos variados: projeta a posicao
    // lateral sobre o contorno pelo ponto mais proximo. Cantos convexos sao contornados
    // suavemente pelo raio do CharacterController.
    private bool ProjetarNaBordaGenerica(Collider col, Vector3 posicaoDesejada,
        Vector3 normalPreferida, out Vector3 resultado, out Vector3 normal, out float top)
    {
        resultado = Vector3.zero;
        normal = Vector3.zero;
        top = 0f;
        Bounds b = col.bounds;
        float alturaAmostra = b.max.y - Mathf.Min(.06f, Mathf.Max(.012f, b.size.y * .20f));
        Vector3 probe = new Vector3(posicaoDesejada.x, alturaAmostra, posicaoDesejada.z);
        Vector3 contato = col.ClosestPoint(probe);
        Vector3 radial = Vector3.ProjectOnPlane(probe - contato, Vector3.up);
        if (radial.sqrMagnitude < .0002f)
        {
            radial = normalPreferida;
            if (radial.sqrMagnitude < .0002f)
                radial = Vector3.ProjectOnPlane(posicaoDesejada - b.center, Vector3.up);
        }
        if (radial.sqrMagnitude < .0002f) return false;
        normal = radial.normalized;
        if (!TentarEncontrarTopo(col, contato - normal * .055f, out top)) return false;
        Vector3 p = contato + normal * (cc.radius + afastamentoExtra);
        resultado = new Vector3(p.x, top - quantoAbaixoDoTopoPendurado, p.z);
        return true;
    }

    private static bool TentarEncontrarTopo(Collider col, Vector3 interior, out float topY)
    {
        topY = 0f;
        Bounds b = col.bounds;
        Vector3 inicio = new Vector3(interior.x, b.max.y + .35f, interior.z);
        RaycastHit hit;
        if (col.Raycast(new Ray(inicio, Vector3.down), out hit, b.size.y + 1.0f) && hit.normal.y >= .42f)
        {
            topY = hit.point.y;
            return true;
        }
        // Objetos curvos / pontiagudos: buscar mais para dentro, nao assumir um topo
        // a uma altura incorreta atraves de paredes e tetos.
        Vector3 centro = b.center;
        Vector3 deslocamento = Vector3.ProjectOnPlane(centro - interior, Vector3.up);
        if (deslocamento.sqrMagnitude < .0001f) return false;
        inicio += deslocamento.normalized * Mathf.Min(.16f, deslocamento.magnitude);
        if (col.Raycast(new Ray(inicio, Vector3.down), out hit, b.size.y + 1f) && hit.normal.y >= .42f)
        {
            topY = hit.point.y;
            return true;
        }
        return false;
    }

    private void Agarrar(Collider col, BordaPenduravel borda, Vector3 pos, Vector3 normal,
        float topo, float parametro, bool caixa)
    {
        superficieAtual = col;
        bordaAtual = borda;
        normalFace = normal;
        alturaTopo = topo;
        parametroContorno = parametro;
        contornoDeCaixa = caixa;
        pendurado = true;
        cc.enabled = false;
        movimento.DefinirBloqueioExterno(true);
        transform.position = pos;
        AlinharFace(true);
    }

    private void AlinharFace(bool imediato)
    {
        if (!alinharOlharComFace || normalFace.sqrMagnitude < .1f) return;
        Quaternion destino = Quaternion.LookRotation(-normalFace, Vector3.up);
        transform.rotation = imediato ? destino :
            Quaternion.RotateTowards(transform.rotation, destino, 300f * Time.deltaTime);
    }

    private void PercorrerContorno(float delta)
    {
        if (superficieAtual == null || !superficieAtual.enabled)
        {
            Soltar(false);
            return;
        }

        int passos = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta) / passoMaximoNoContorno));
        float trecho = delta / passos;
        for (int i = 0; i < passos; i++)
        {
            Vector3 destino, novaNormal;
            float novoTopo = alturaTopo;
            float novoParametro = parametroContorno;

            ContornoCaixa caixa;
            if (contornoDeCaixa && superficieAtual is BoxCollider &&
                ObterContornoCaixa((BoxCollider)superficieAtual, out caixa))
            {
                novoParametro = Mathf.Repeat(parametroContorno + trecho, caixa.Comprimento);
                Vector3 ponto;
                caixa.Avaliar(novoParametro, out ponto, out novaNormal);
                destino = new Vector3(ponto.x, superficieAtual.bounds.max.y - quantoAbaixoDoTopoPendurado, ponto.z);
                novoTopo = superficieAtual.bounds.max.y;
            }
            else
            {
                // O vetor tangente muda a cada passo conforme a normal da superficie.
                // Dessa forma A/D vira automaticamente a esquina de formas convexas.
                Vector3 lateral = Vector3.Cross(normalFace, Vector3.up).normalized;
                Vector3 pretendido = transform.position + lateral * trecho;
                if (!ProjetarNaBordaGenerica(superficieAtual, pretendido, normalFace,
                    out destino, out novaNormal, out novoTopo)) break;
                if (Mathf.Abs(novoTopo - alturaTopo) > .20f) break;
                if (DistanciaHorizontal(destino, transform.position) > Mathf.Abs(trecho) + .12f) break;
            }

            if (!CapsulaLivre(destino, superficieAtual)) break;
            transform.position = destino;
            normalFace = novaNormal;
            alturaTopo = novoTopo;
            parametroContorno = novoParametro;
        }
        AlinharFace(false);
    }

    private bool TentarTransferirEntreObjetos(int direcao)
    {
        if (bordaAtual == null || superficieAtual == null) return false;
        ConexaoPendurada link = bordaAtual.GetComponent<ConexaoPendurada>();
        if (link == null) return false;
        BordaPenduravel proxima = direcao > 0 ? link.proximaDireita : link.proximaEsquerda;
        if (proxima == null || !proxima.isActiveAndEnabled || proxima.Caixa == null || !proxima.Caixa.enabled)
            return false;
        Collider destinoCol = proxima.Caixa;
        if (Mathf.Abs(destinoCol.bounds.max.y - alturaTopo) > link.diferencaMaximaDeAltura) return false;
        if (DistanciaHorizontal(transform.position, destinoCol.bounds.ClosestPoint(transform.position)) > link.alcanceMaximo)
            return false;

        Vector3 pos, norm;
        float top, s;
        bool box;
        // Ponto de saida perto da outra borda, sem exigir que o jogador caia.
        Vector3 tentativa = transform.position + Vector3.Cross(normalFace, Vector3.up) * direcao * .24f;
        if (!PontoProximoParaTransferencia(destinoCol, tentativa, out pos, out norm, out top, out s, out box))
            return false;
        if (DistanciaHorizontal(transform.position, pos) > link.alcanceMaximo + .25f) return false;
        if (!CapsulaLivre(pos, destinoCol)) return false;
        if (animacao != null) StopCoroutine(animacao);
        animacao = StartCoroutine(AnimarTransferencia(destinoCol, proxima, pos, norm, top, s, box));
        return true;
    }

    private bool PontoProximoParaTransferencia(Collider col, Vector3 referencia,
        out Vector3 pos, out Vector3 norm, out float top, out float s, out bool box)
    {
        pos = Vector3.zero; norm = Vector3.zero; top = 0f; s = 0f; box = false;
        ContornoCaixa c;
        if (col is BoxCollider && ObterContornoCaixa((BoxCollider)col, out c))
        {
            s = ParametroMaisProximo(c, referencia);
            Vector3 ponto;
            c.Avaliar(s, out ponto, out norm);
            top = col.bounds.max.y;
            pos = new Vector3(ponto.x, top - quantoAbaixoDoTopoPendurado, ponto.z);
            box = true;
            return true;
        }
        return ProjetarNaBordaGenerica(col, referencia, normalFace, out pos, out norm, out top);
    }

    private IEnumerator AnimarTransferencia(Collider destinoCol, BordaPenduravel destinoBorda,
        Vector3 destino, Vector3 normal, float topo, float parametro, bool caixa)
    {
        transferindo = true;
        Vector3 inicio = transform.position;
        float duracao = Mathf.Max(.08f, duracaoTransferencia);
        float t = 0f;
        while (t < duracao)
        {
            t += Time.deltaTime;
            float f = Mathf.Clamp01(t / duracao);
            transform.position = Vector3.Lerp(inicio, destino, f) + Vector3.up *
                (alturaArcoTransferencia * Mathf.Sin(f * Mathf.PI));
            yield return null;
        }
        superficieAtual = destinoCol;
        bordaAtual = destinoBorda;
        normalFace = normal;
        alturaTopo = topo;
        parametroContorno = parametro;
        contornoDeCaixa = caixa;
        transform.position = destino;
        AlinharFace(true);
        transferindo = false;
        animacao = null;
    }

    // A subida deixa de exigir que o centro do jogador passe por cima de uma
    // prateleira estreita. O ponto de chegada e calculado a partir da face,
    // procurando um pequeno lugar livre sobre a superficie real.
    private void TentarSubir()
    {
        if (superficieAtual == null || (bordaAtual != null && !bordaAtual.permiteSubir)) return;
        Vector3 chegada;
        if (!AcharLugarParaSubir(out chegada))
        {
            Debug.Log("Scooby: o topo esta ocupado ou nao ha apoio seguro nessa borda. Caminhe com A/D e tente W novamente.");
            return;
        }
        if (animacao != null) StopCoroutine(animacao);
        animacao = StartCoroutine(AnimarSubida(chegada));
    }

    private bool AcharLugarParaSubir(out Vector3 chegada)
    {
        chegada = Vector3.zero;
        if (superficieAtual == null) return false;
        Vector3 borda = transform.position - normalFace * (cc.radius + afastamentoExtra);
        Vector3 lateral = Vector3.Cross(normalFace, Vector3.up).normalized;
        float[] recuos = { .10f, .18f, .27f, .37f, .48f, .62f };
        float[] lados = { 0f, -.13f, .13f, -.27f, .27f };
        foreach (float deslocamento in lados)
        {
            foreach (float recuo in recuos)
            {
                Vector3 amostra = borda - normalFace * recuo + lateral * deslocamento;
                RaycastHit hit;
                Vector3 raioOrigem = new Vector3(amostra.x, superficieAtual.bounds.max.y + .35f, amostra.z);
                if (!superficieAtual.Raycast(new Ray(raioOrigem, Vector3.down), out hit,
                    superficieAtual.bounds.size.y + 1f)) continue;
                if (hit.normal.y < .55f) continue;
                Vector3 destino = new Vector3(amostra.x, hit.point.y + .065f, amostra.z);
                if (!CapsulaLivre(destino, superficieAtual)) continue;
                chegada = destino;
                return true;
            }
        }
        return false;
    }

    private IEnumerator AnimarSubida(Vector3 destino)
    {
        subindo = true;
        Vector3 inicio = transform.position;
        // Primeiro elevamos o corpo do lado de fora da borda; so depois o
        // trazemos para cima dela. Isso funciona em prateleiras finas.
        Vector3 exteriorAlto = new Vector3(inicio.x, destino.y + .12f, inicio.z);
        float duracao = Mathf.Max(.16f, duracaoSubida);
        float t = 0f;
        while (t < duracao)
        {
            t += Time.deltaTime;
            float f = Mathf.Clamp01(t / duracao);
            float suave = f * f * (3f - 2f * f);
            if (suave <= .5f)
            {
                transform.position = Vector3.Lerp(inicio, exteriorAlto, suave * 2f);
            }
            else
            {
                transform.position = Vector3.Lerp(exteriorAlto, destino, (suave - .5f) * 2f);
            }
            transform.position += Vector3.up * (arcoSubida * Mathf.Sin(f * Mathf.PI));
            yield return null;
        }
        transform.position = destino;
        animacao = null;
        EncerrarPendurada();
    }

    private static float DistanciaHorizontal(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;
        return Mathf.Sqrt(x * x + z * z);
    }

    private bool SemObstaculosEntre(Vector3 origemPes, Vector3 destinoPes, Collider alvo, float topo)
    {
        Vector3 inicio = new Vector3(origemPes.x, topo - .035f, origemPes.z);
        Vector3 fim = new Vector3(destinoPes.x, inicio.y, destinoPes.z);
        Vector3 raio = fim - inicio;
        if (raio.sqrMagnitude < .0002f) return true;
        RaycastHit[] hits = Physics.RaycastAll(inicio, raio.normalized, raio.magnitude,
            ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Collider c = hit.collider;
            if (c == null || c == alvo || c == cc || c.transform.IsChildOf(transform)) continue;
            return false;
        }
        return true;
    }

    private bool CapsulaLivre(Vector3 pes, Collider ignorar)
    {
        float raio = Mathf.Max(.045f, cc.radius - .035f);
        Vector3 centro = pes + cc.center;
        float meiaReta = Mathf.Max(0f, cc.height * .5f - raio);
        Vector3 baixo = centro - Vector3.up * meiaReta;
        Vector3 alto = centro + Vector3.up * meiaReta;
        Collider[] hits = Physics.OverlapCapsule(baixo, alto, raio, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            if (c == null || c == ignorar || c == cc || c.transform.IsChildOf(transform)) continue;
            // Os suportes menores de uma MESMA prateleira nao devem impedir
            // a pendurada: o corpo real do jogador permanece fora da prancha.
            if (ignorar != null && c.transform.parent == ignorar.transform &&
                c.bounds.max.y <= ignorar.bounds.min.y + .15f) continue;
            return false;
        }
        return true;
    }

    private void Soltar(bool afastar)
    {
        if (afastar) transform.position += normalFace * .14f - Vector3.up * .08f;
        if (animacao != null) { StopCoroutine(animacao); animacao = null; }
        EncerrarPendurada();
    }

    private void EncerrarPendurada()
    {
        pendurado = false;
        subindo = false;
        transferindo = false;
        superficieAtual = null;
        bordaAtual = null;
        if (cc != null && !cc.enabled) cc.enabled = true;
        if (movimento != null) movimento.DefinirBloqueioExterno(false);
        proximoAgarre = Time.time + atrasoParaNovoAgarre;
        comandoQAte = -1f;
        estavaNoChao = false;
    }

    private void OnDisable()
    {
        if (!EstaPendurado) return;
        if (animacao != null) { StopCoroutine(animacao); animacao = null; }
        EncerrarPendurada();
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarDicas) return;
        float largura = Mathf.Min(960f, Screen.width - 24f);
        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.024f, 18f, 27f));
        estilo.alignment = TextAnchor.MiddleCenter;
        estilo.wordWrap = true;
        Rect painel = new Rect((Screen.width - largura) * .5f, Screen.height - 92f, largura, 65f);
        if (EstaPendurado)
            SRV273Proxy_943070538E2FB7.Box("SRV273Proxy_943070538E2FB7_903_0", painel, "PENDURADO | A/D: contornar | W: subir | S: soltar | A/D + Espaco: transferir", estilo);
        else if (Time.time < mostrarDicaAte)
            SRV273Proxy_943070538E2FB7.Box("SRV273Proxy_943070538E2FB7_905_1", painel, dicaManual, estilo);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_943070538E2FB7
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

