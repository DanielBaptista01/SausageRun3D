using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SausageRun59
{
    /// <summary>
    /// Etapa 59: barreira da lente contra superficies visiveis do mapa.
    /// Nao altera materiais, meshes, cullingMask, Near Clip, controles de mouse ou WASD.
    /// Os colliders espelho vivem em uma PhysicsScene PRIVADA; nao afetam as mordidas,
    /// Rigidbody, NavMesh, triggers ou colisores normais do jogo.
    /// Quando a lente se aproxima, devolve o proprio JOGADOR a ultima posicao segura.
    /// Assim a camera nao e empurrada para dentro da cabeca do Scooby.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(32000)]
    public sealed class SR59BarreiraVisaoExterna : MonoBehaviour
    {
        [Header("Referencias reais da cena")]
        public Transform scooby;
        public Camera cameraOlhos;
        public Transform[] pontosInterioresBaus = new Transform[0];

        [Header("Seguranca da camera")]
        [Min(.005f)] public float folgaDaPele = .035f;
        [Range(1f, 8f)] public float distanciaDescoberta = 3.5f;
        [Range(.1f, 2f)] public float intervaloDescoberta = .30f;
        [Range(32, 800)] public int maximoProxies = 400;
        [Range(.1f, 1.0f)] public float maximoRecuoQuadro = .65f;
        [Min(1f)] public float distanciaParaReconhecerTeleporte = 2.0f;
        [Range(.15f, 1.2f)] public float proximidadeInteriorBau = .68f;
        public bool mostrarDiagnostico;

        [Header("Cobertura de geometria")]
        [Tooltip("Ao nao conseguir carregar um MeshCollider fiel, usa a caixa do Renderer (mais conservadora).")]
        public bool aceitarCaixaConservadora = true;
        [Tooltip("Objetos Skin animados fora do Scooby recebem caixa de limites conservadora.")]
        public bool incluirOutrosSkinned = true;

        public int ProxiesAtivos { get { return proxies.Count; } }
        public int ObjetosComCaixaConservadora { get { return totalCaixas; } }
        public int ObjetosSemCobertura { get { return semCobertura; } }
        public bool UltimaVerificacaoSegura { get; private set; }
        public string UltimoContato { get; private set; }
        public int RecuosAplicados { get; private set; }

        private sealed class Proxy
        {
            public Renderer visual;
            public Transform original;
            public GameObject objeto;
            public bool caixaMundo;
            public BoxCollider caixa;
        }

        private readonly Dictionary<Renderer, Proxy> proxies = new Dictionary<Renderer, Proxy>();
        private readonly HashSet<Renderer> falhasUnicas = new HashSet<Renderer>();
        private readonly Dictionary<Mesh, Mesh> facesInvertidas = new Dictionary<Mesh, Mesh>();
        private readonly Dictionary<Collider, Renderer> referenciaCollider = new Dictionary<Collider, Renderer>();
        private readonly Collider[] buffer = new Collider[256];
        private readonly RaycastHit[] hits = new RaycastHit[256];

        private Scene cenaPrivada;
        private PhysicsScene fisicaPrivada;
        private SphereCollider sonda;
        private GameObject sondaObjeto;
        private Vector3 ultimoOlhoSeguro;
        private bool temOlhoSeguro;
        private float proximaDescoberta;
        private Vector3 ultimoCentroVarredura;
        private bool inicializado;
        private bool avisoInicial;
        private int totalCaixas;
        private int semCobertura;
        private int ultimoQuadroValidado = -1;
        private Vector3 ultimaCameraValidada;
        private MonoBehaviour helperBau58;
        private PropertyInfo propriedadeBauAtivo;
        private bool aguardandoLenteSeguraAposBau;
        private bool avisouLenteAposBau;

        private void Awake()
        {
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            helperBau58 = GetComponent("SR58OlharBau") as MonoBehaviour;
            if (helperBau58) propriedadeBauAtivo = helperBau58.GetType().GetProperty("Ativo");
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            if (!cameraOlhos || !scooby)
            {
                Debug.LogError("[SR59] Instale com referencias ao Scooby e Scooby_Visao_Olhos. Protecao nao iniciada.", this);
                return;
            }
            try
            {
                cenaPrivada = SceneManager.CreateScene("SR59_ProtecaoCamera_" + Guid.NewGuid().ToString("N"),
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                fisicaPrivada = cenaPrivada.GetPhysicsScene();
                if (!fisicaPrivada.IsValid()) throw new InvalidOperationException("PhysicsScene privada invalida");
                sondaObjeto = new GameObject("SR59_SondaCalculo_Invisivel");
                sondaObjeto.hideFlags = HideFlags.HideInHierarchy;
                SceneManager.MoveGameObjectToScene(sondaObjeto, cenaPrivada);
                sonda = sondaObjeto.AddComponent<SphereCollider>();
                sonda.isTrigger = true;
                sonda.enabled = false; // ComputePenetration nao depende da simulacao desse collider
                inicializado = true;
                DescobrirSuperficies();
                SincronizarProxies();
                Physics.SyncTransforms();
                if (PontoLivre(transform.position, RaioDaLente(), out _))
                {
                    ultimoOlhoSeguro = transform.position;
                    temOlhoSeguro = true;
                    UltimaVerificacaoSegura = true;
                }
                else
                {
                    UltimaVerificacaoSegura = false;
                    Debug.LogWarning("[SR59] CAMERA INICIA EM CONTATO COM SUPERFICIE. Recalibre a origem dos olhos antes de testar; nao existe recuo historico ainda.", this);
                }
                RenderPipelineManager.beginCameraRendering += InicioCameraSRP;
                Camera.onPreCull += InicioCameraBuiltin;
            }
            catch (Exception e)
            {
                Debug.LogError("[SR59] Falha ao iniciar barreira visual: " + e.Message, this);
                Liberar();
            }
        }

        private void OnDisable() { Liberar(); }
        private void OnDestroy() { Liberar(); }

        private void Liberar()
        {
            RenderPipelineManager.beginCameraRendering -= InicioCameraSRP;
            Camera.onPreCull -= InicioCameraBuiltin;
            inicializado = false;
            foreach (KeyValuePair<Mesh, Mesh> par in facesInvertidas) if (par.Value) Destroy(par.Value);
            facesInvertidas.Clear();
            proxies.Clear();
            falhasUnicas.Clear();
            referenciaCollider.Clear();
            if (sondaObjeto) Destroy(sondaObjeto);
            sondaObjeto = null;
            sonda = null;
            Scene aDescarregar = cenaPrivada;
            cenaPrivada = default(Scene);
            if (aDescarregar.IsValid() && aDescarregar.isLoaded)
                SceneManager.UnloadSceneAsync(aDescarregar);
            temOlhoSeguro = false;
        }

        private static Mesh CriarContraFaces(Mesh m)
        {
            if (!m || !m.isReadable) return null;
            Mesh reverso = new Mesh { name = "SR59_ContraFace_" + m.name };
            reverso.indexFormat = m.vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            reverso.vertices = m.vertices;
            int[] inds = m.triangles;
            for (int i = 0; i + 2 < inds.Length; i += 3)
            {
                int b = inds[i + 1]; inds[i + 1] = inds[i + 2]; inds[i + 2] = b;
            }
            reverso.triangles = inds;
            reverso.RecalculateBounds();
            return reverso;
        }

        private bool Elegivel(Renderer r)
        {
            return r && r.enabled && r.gameObject.activeInHierarchy &&
                   !r.transform.IsChildOf(scooby) &&
                   r.gameObject.scene != cenaPrivada &&
                   (r is MeshRenderer || (incluirOutrosSkinned && r is SkinnedMeshRenderer));
        }

        private void Registrar(Collider c, Renderer r)
        {
            if (c) referenciaCollider[c] = r;
        }

        private void CriarProxy(Renderer r)
        {
            if (proxies.ContainsKey(r)) return;
            if (proxies.Count >= maximoProxies)
            {
                if (falhasUnicas.Add(r)) semCobertura++;
                return;
            }
            Proxy p = new Proxy { visual = r, original = r.transform };
            GameObject go = new GameObject("SR59_Superficie_" + r.name);
            SceneManager.MoveGameObjectToScene(go, cenaPrivada);
            p.objeto = go;
            try
            {
                MeshRenderer renderMesh = r as MeshRenderer;
                MeshFilter filtro = renderMesh ? renderMesh.GetComponent<MeshFilter>() : null;
                Mesh mesh = filtro ? filtro.sharedMesh : null;
                if (mesh && mesh.isReadable && mesh.vertexCount >= 3)
                {
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                    MeshCollider frente = go.AddComponent<MeshCollider>();
                    frente.sharedMesh = mesh;
                    Registrar(frente, r);
                    if (!facesInvertidas.TryGetValue(mesh, out Mesh reverso))
                    {
                        reverso = CriarContraFaces(mesh);
                        facesInvertidas.Add(mesh, reverso);
                    }
                    if (reverso)
                    {
                        // Contra-faces = colisao mesmo que o mesh seja uma parede de UM plano.
                        MeshCollider tras = go.AddComponent<MeshCollider>();
                        tras.sharedMesh = reverso;
                        Registrar(tras, r);
                    }
                }
                else
                {
                    if (!aceitarCaixaConservadora) throw new InvalidOperationException("Mesh nao legivel e caixa desativada");
                    // Bounds mundo de um modelo nao-legivel: seguro, embora possa bloquear mais cedo.
                    p.caixaMundo = true;
                    p.caixa = go.AddComponent<BoxCollider>();
                    Registrar(p.caixa, r);
                    totalCaixas++;
                }
                proxies.Add(r, p);
            }
            catch (Exception ex)
            {
                if (falhasUnicas.Add(r)) semCobertura++;
                if (semCobertura <= 8) Debug.LogWarning("[SR59] Modelo sem proxy: " + r.name + ". " + ex.Message, r);
                foreach (Collider c in go.GetComponents<Collider>()) referenciaCollider.Remove(c);
                Destroy(go);
            }
        }

        private void DescobrirSuperficies()
        {
            if (!inicializado) return;
            Vector3 centro = transform.position;
            float d2 = (distanciaDescoberta + 1f) * (distanciaDescoberta + 1f);
            // Revarrer permite reconhecer objetos movidos, instanciados ou ativados em jogo.
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!Elegivel(r) || r.bounds.SqrDistance(centro) > d2 || proxies.ContainsKey(r)) continue;
                CriarProxy(r);
            }
            if (incluirOutrosSkinned)
                foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                {
                    if (!Elegivel(r) || r.bounds.SqrDistance(centro) > d2 || proxies.ContainsKey(r)) continue;
                    CriarProxy(r);
                }
            ultimoCentroVarredura = centro;
            proximaDescoberta = Time.unscaledTime + intervaloDescoberta;
        }

        private void SincronizarProxies()
        {
            if (!inicializado) return;
            var mortos = new List<Renderer>();
            Vector3 centro = transform.position;
            foreach (KeyValuePair<Renderer, Proxy> par in proxies)
            {
                Proxy p = par.Value;
                if (!p.visual || !p.objeto)
                {
                    mortos.Add(par.Key);
                    if (p.objeto) Destroy(p.objeto);
                    continue;
                }
                // Evict proxies antigos, nao deixar o limite esgotar apos atravessar salas.
                float distanciaQuadrada = p.visual.bounds.SqrDistance(centro);
                if (distanciaQuadrada > (distanciaDescoberta + 5f) * (distanciaDescoberta + 5f))
                {
                    mortos.Add(par.Key);
                    Destroy(p.objeto);
                    continue;
                }
                bool ativo = Elegivel(p.visual) && distanciaQuadrada <
                    (distanciaDescoberta + 1.5f) * (distanciaDescoberta + 1.5f);
                if (p.objeto.activeSelf != ativo) p.objeto.SetActive(ativo);
                if (!ativo) continue;
                if (p.caixaMundo)
                {
                    Bounds b = p.visual.bounds;
                    p.objeto.transform.position = b.center;
                    p.objeto.transform.rotation = Quaternion.identity;
                    p.objeto.transform.localScale = Vector3.one;
                    p.caixa.center = Vector3.zero;
                    p.caixa.size = new Vector3(Mathf.Max(.001f, b.size.x), Mathf.Max(.001f, b.size.y), Mathf.Max(.001f, b.size.z));
                }
                else
                {
                    p.objeto.transform.SetPositionAndRotation(p.original.position, p.original.rotation);
                    p.objeto.transform.localScale = p.original.lossyScale;
                }
            }
            foreach (Renderer r in mortos)
            {
                Proxy p = proxies[r];
                if (p.objeto)
                    foreach (Collider c in p.objeto.GetComponents<Collider>()) referenciaCollider.Remove(c);
                proxies.Remove(r);
            }
            Physics.SyncTransforms();
        }

        private float RaioDaLente()
        {
            float near = Mathf.Clamp(cameraOlhos.nearClipPlane, .005f, .12f);
            float tan = Mathf.Tan(Mathf.Clamp(cameraOlhos.fieldOfView, 15f, 150f) * Mathf.Deg2Rad * .5f);
            float a = Mathf.Max(.5f, cameraOlhos.aspect);
            // Circunscreve ORIGEM e quatro cantos do near plane; protege toda a imagem.
            return Mathf.Clamp(near * Mathf.Sqrt(1f + tan * tan * (1f + a * a)) + folgaDaPele, .045f, .30f);
        }

        private bool PontoLivre(Vector3 ponto, float raio, out Vector3 empurrao)
        {
            empurrao = Vector3.zero;
            if (!inicializado) return true;
            if (sonda) sonda.radius = raio;
            int n = fisicaPrivada.OverlapSphere(ponto, raio, buffer, ~0, QueryTriggerInteraction.Ignore);
            bool toca = false;
            float maior = 0f;
            for (int i = 0; i < n; ++i)
            {
                Collider c = buffer[i];
                if (!c || !c.enabled) continue;
                toca = true;
                if (referenciaCollider.TryGetValue(c, out Renderer r)) UltimoContato = r ? r.name : c.name;
                if (sonda && Physics.ComputePenetration(sonda, ponto, Quaternion.identity,
                        c, c.transform.position, c.transform.rotation, out Vector3 normal, out float distancia))
                {
                    if (distancia > maior) { maior = distancia; empurrao = normal * (distancia + folgaDaPele); }
                }
            }
            return !toca;
        }

        private bool CaminhoLivre(Vector3 antes, Vector3 agora, float raio, out Vector3 seguro)
        {
            seguro = agora;
            Vector3 delta = agora - antes;
            float comprimento = delta.magnitude;
            if (comprimento < .0001f) return true;
            Vector3 direcao = delta / comprimento;
            // Multiple hits: detecta superficies finas e contra-faces, nao apenas o primeiro collider.
            int n = fisicaPrivada.SphereCast(antes, raio, direcao, hits, comprimento + .01f, ~0, QueryTriggerInteraction.Ignore);
            float distancia = comprimento;
            bool colidiu = false;
            for (int i = 0; i < n; ++i)
            {
                RaycastHit h = hits[i];
                if (!h.collider) continue;
                colidiu = true;
                if (h.distance < distancia) distancia = h.distance;
                if (referenciaCollider.TryGetValue(h.collider, out Renderer r)) UltimoContato = r ? r.name : h.collider.name;
            }
            if (colidiu) seguro = antes + direcao * Mathf.Max(0f, distancia - folgaDaPele);
            return !colidiu;
        }

        private bool CameraEspecial()
        {
            // A camera do esconderijo é propositalmente colocada junto à borda da tampa.
            // Não deixe o SR59 empurrar a raiz do Scooby por contato com Tampa_Madeira:
            // isto causa o contador de recuos subir e invalida o ponto de vista do baú.
            // O bloqueio de paredes permanece integralmente ativo FORA do baú.
            var olhar61 = GetComponent<SausageRun61.SR61VisaoBauAberto>();
            if (olhar61 && olhar61.isActiveAndEnabled &&
                (olhar61.EstaEscondidoEmBau || olhar61.TransicaoSaidaAtiva))
            {
                // Nao reaproveitar a posicao segura ANTIGA (da borda do bau).
                // Quando sair, aguardar uma nova posicao segura da camera normal.
                aguardandoLenteSeguraAposBau = true;
                return true;
            }
            // Resiliência quando a referência anterior ainda não atualizou neste frame.
            foreach (var bau in FindObjectsByType<SausageRun61.SR61BauOrientacao>(FindObjectsSortMode.None))
                if (bau && bau.isActiveAndEnabled && bau.ScoobyEstaDentro(scooby))
                    return true;
            if (helperBau58 && propriedadeBauAtivo != null)
            {
                try { if ((bool)propriedadeBauAtivo.GetValue(helperBau58, null)) return true; }
                catch (Exception) { }
            }
            if (scooby && pontosInterioresBaus != null)
                foreach (Transform p in pontosInterioresBaus)
                    if (p && Vector3.Distance(scooby.position, p.position) < proximidadeInteriorBau)
                        return true;
            return false;
        }

        private void LateUpdate() { ValidarAntesDoDesenho(); }
        private void InicioCameraBuiltin(Camera c) { if (c == cameraOlhos) ValidarAntesDoDesenho(); }
        private void InicioCameraSRP(ScriptableRenderContext ctx, Camera c) { if (c == cameraOlhos) ValidarAntesDoDesenho(); }

        private void ValidarAntesDoDesenho()
        {
            if (!inicializado || !cameraOlhos || !scooby || !isActiveAndEnabled || CameraEspecial())
            {
                temOlhoSeguro = false; // No bau a camera pertence a mecanica de esconderijo.
                return;
            }
            if (ultimoQuadroValidado == Time.frameCount && (transform.position - ultimaCameraValidada).sqrMagnitude < 1e-8f)
                return;
            ultimoQuadroValidado = Time.frameCount;
            if (Time.unscaledTime >= proximaDescoberta ||
                (transform.position - ultimoCentroVarredura).sqrMagnitude > .64f)
                DescobrirSuperficies();
            SincronizarProxies();
            float raio = RaioDaLente();
            Vector3 desejado = transform.position;
            bool livre = PontoLivre(desejado, raio, out Vector3 mtd);
            if (aguardandoLenteSeguraAposBau)
            {
                // Ao voltar do esconderijo, NUNCA empurrar a RAIZ do Scooby
                // usando a posicao da lente do bau. Armar uma nova referencia
                // apenas apos o FP ficar realmente fora das superficies.
                if (!livre)
                {
                    UltimaVerificacaoSegura = false;
                    temOlhoSeguro = false;
                    if (!avisouLenteAposBau)
                    {
                        Debug.LogWarning("[SR64/SR59] Ao sair do bau, camera FP ainda em contato com geometria. " +
                            "Revisar pontoSaida e pose FP, sem mover a raiz do Scooby.", this);
                        avisouLenteAposBau = true;
                    }
                    return;
                }
                aguardandoLenteSeguraAposBau = false;
                avisouLenteAposBau = false;
                ultimoOlhoSeguro = desejado;
                temOlhoSeguro = true;
                UltimaVerificacaoSegura = true;
                ultimaCameraValidada = desejado;
                return;
            }
            Vector3 candidato = desejado;
            bool caminhoLivre = true;
            if (temOlhoSeguro)
            {
                float distancia = Vector3.Distance(ultimoOlhoSeguro, desejado);
                if (distancia < distanciaParaReconhecerTeleporte)
                    caminhoLivre = CaminhoLivre(ultimoOlhoSeguro, desejado, raio, out candidato);
                else temOlhoSeguro = false; // Respawn/cinematica: nao voltar kilometros na cena.
            }
            if (livre && caminhoLivre)
            {
                ultimoOlhoSeguro = desejado;
                temOlhoSeguro = true;
                UltimaVerificacaoSegura = true;
                ultimaCameraValidada = desejado;
                return;
            }

            Vector3 correcao = Vector3.zero;
            if (temOlhoSeguro) correcao = candidato - desejado;
            if (correcao.sqrMagnitude < 1e-8f && mtd.sqrMagnitude > 1e-8f) correcao = mtd;
            else
            {
                // Ultimo recurso: examina pequenos passos ao redor SEM assumir lado da parede.
                Vector3[] testes = { -transform.forward, -scooby.forward, scooby.right,
                    -scooby.right, scooby.up, -scooby.up, transform.forward };
                for (int j = 1; j <= 8 && correcao == Vector3.zero; ++j)
                    foreach (Vector3 eixo in testes)
                    {
                        Vector3 tentativa = desejado + eixo.normalized * (j * raio * .5f);
                        if (PontoLivre(tentativa, raio, out _)) { correcao = tentativa - desejado; break; }
                    }
            }

            if (correcao.sqrMagnitude < 1e-8f)
            {
                UltimaVerificacaoSegura = false;
                if (!avisoInicial)
                {
                    Debug.LogError("[SR59] A lente iniciou dentro/atras de superficie e nao foi possivel determinar o lado externo. " +
                        "NÃO marque como corrigido: revise o olho inicial e os modelos (Console).", this);
                    avisoInicial = true;
                }
                return;
            }
            if (correcao.magnitude > maximoRecuoQuadro)
            {
                UltimaVerificacaoSegura = false;
                if (!avisoInicial)
                {
                    Debug.LogWarning("[SR59] Recuo necessario excede limite por quadro. Revise spawn e posicao ocular. Contato: " + UltimoContato, this);
                    avisoInicial = true;
                }
                correcao = Vector3.ClampMagnitude(correcao, maximoRecuoQuadro);
            }
            // FUNDAMENTAL: mover a RAIZ, nao apenas a camera. Preserva ponto ocular e animacao.
            // O controlador WASD pode tentar avancar novamente no proximo frame; a barreira
            // para o movimento sem deslocar a lente para dentro da cabeca.
            scooby.position += correcao;
            // A camera normalmente e filha do Scooby; suportar hierarquia externa tambem.
            if (!transform.IsChildOf(scooby)) transform.position += correcao;
            Physics.SyncTransforms();
            Vector3 resultado = transform.position;
            bool agoraLivre = PontoLivre(resultado, raio, out _);
            UltimaVerificacaoSegura = agoraLivre;
            if (agoraLivre) { ultimoOlhoSeguro = resultado; temOlhoSeguro = true; }
            ultimaCameraValidada = resultado;
            RecuosAplicados++;
            if (mostrarDiagnostico && Time.frameCount % 90 == 0)
                Debug.Log("[SR59] BARRADO em " + UltimoContato + " | recuo " + correcao.magnitude.ToString("F3") + " | seguro=" + agoraLivre, this);
        }

        private void OnGUI()
        {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

            if (!mostrarDiagnostico || !Application.isPlaying) return;
            SRV273Proxy_4260A3846F6A49.Label("SRV273Proxy_4260A3846F6A49_529_0", new Rect(15, Screen.height - 45, 1100, 40),
                "SR59 | objetos: " + ProxiesAtivos + " | recuos: " + RecuosAplicados +
                " | seguro: " + UltimaVerificacaoSegura + " | contato: " + UltimoContato);
        }
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_4260A3846F6A49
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

