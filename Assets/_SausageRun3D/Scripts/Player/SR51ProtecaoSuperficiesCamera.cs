using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 51 — protege a lente com consultas em uma PhysicsScene PRIVADA.
/// Nenhum collider da cena do jogo e alterado, e nao se modifica WASD/fisica.
/// O modelo renderizado continua original e integral, sem recortar triangulos.
/// </summary>
[DefaultExecutionOrder(32500)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class SR51ProtecaoSuperficiesCamera : MonoBehaviour
{
    [Header("Referencias da cena real")]
    public Transform raizScooby;
    public Transform ancoraOcularExterna;
    public SkinnedMeshRenderer malhaScooby;

    [Header("Protecao fisica EXCLUSIVA da camera")]
    [Range(0.02f, 0.12f)] public float raioLente = 0.055f;
    [Range(0.003f, 0.03f)] public float nearClipMaximo = 0.012f;
    [Range(0.25f, 2f)] public float alcanceMovimentoLente = 0.85f;
    [Range(8, 40)] public float raioCarregamentoGeometria = 22f;
    [Range(0.05f, 0.5f)] public float intervaloBakeCorpo = 0.15f;
    [Range(0.25f, 4f)] public float intervaloVarredura = 1.5f;
    public bool acompanharAncora = true;
    public bool protegerCorpoOriginal = true;
    [Header("Compatibilidade com esconderijos / cameras especiais")]
    public bool respeitarCameraDeEsconderijo = true;
    [Range(0.3f, 1.5f)] public float distanciaDesvioCameraEspecial = 0.75f;
    public bool diagnostico = false;
    [Range(300, 4000)] public int limiteProxies = 1800;

    private sealed class Proxy
    {
        public Transform fonte;
        public MeshCollider collider;
        public Vector3 pos;
        public Quaternion rot;
        public Vector3 escala;
        public bool eCorpo;
    }

    private readonly List<Proxy> proxies = new List<Proxy>();
    private readonly HashSet<int> fontesRegistradas = new HashSet<int>();
    private readonly Collider[] sobrepostos = new Collider[96];
    private Scene cenaPrivada;
    private PhysicsScene fisicaPrivada;
    private Camera cameraAlvo;
    private Mesh meshAnimada;
    private Proxy corpoProxy;
    private bool pronto;
    private bool temPosicaoSegura;
    private bool emConsulta;
    private int ultimoQuadro = -1;
    private float proximoBake;
    private float proximaVarredura;
    private Vector3 ultimaSegura;
    private Vector3 ultimaPosicaoRaiz;
    private int recusas;
    private int avisos;
    private bool cameraEspecialAtiva;

    public int QuantidadeProxies => proxies.Count;
    public int BloqueiosEfetuados => recusas;

    private void OnEnable()
    {
        cameraAlvo = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += AntesDeRenderizarSRP;
        Camera.onPreCull += AntesDeRenderizarBuiltin;
    }

    private void Start()
    {
        if (raizScooby == null || cameraAlvo == null)
        {
            Debug.LogError("[SR51] Raiz Scooby ou Camera nao configurados. Protecao desativada; nao inventarei posicoes.", this);
            enabled = false;
            return;
        }
        try
        {
            cenaPrivada = SceneManager.CreateScene("SR51_CAMERA_APENAS_" + this.GetScoobyRuntimeKey66(),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            fisicaPrivada = cenaPrivada.GetPhysicsScene();
            if (!fisicaPrivada.IsValid()) throw new Exception("PhysicsScene privada invalida");
            // Nada e copiado para a PhysicsScene normal do gameplay.
            SincronizarGeometriaEstatica(true);
            if (protegerCorpoOriginal && malhaScooby != null)
                CriarProxyCorpo();
            AtualizarCorpo(true);
            Physics.SyncTransforms();
            ultimaPosicaoRaiz = raizScooby.position;
            Vector3 desejada = acompanharAncora && ancoraOcularExterna != null ? ancoraOcularExterna.position : transform.position;
            if (EncontrarPosicaoLivre(desejada, out ultimaSegura))
            {
                temPosicaoSegura = true;
                transform.position = ultimaSegura;
            }
            else
            {
                Debug.LogError("[SR51] Camera iniciou dentro/ao lado de geometria sem posicao livre no raio de seguranca. " +
                               "Confira a ancora no Scene View: protecao nao valida para esta pose.", this);
                temPosicaoSegura = false;
            }
            pronto = true;
            if (diagnostico) Debug.Log("[SR51] Geometria em physics scene ISOLADA: " + proxies.Count +
                                       " proxies; inicio seguro: " + temPosicaoSegura, this);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex, this);
            pronto = false;
            enabled = false;
        }
    }

    private void LateUpdate() { Proteger(); }

    private void AntesDeRenderizarSRP(ScriptableRenderContext context, Camera camera)
    {
        if (GraphicsSettings.currentRenderPipeline != null && camera == cameraAlvo) Proteger();
    }

    private void AntesDeRenderizarBuiltin(Camera camera)
    {
        if (GraphicsSettings.currentRenderPipeline == null && camera == cameraAlvo) Proteger();
    }

    private void Proteger()
    {
        if (!pronto || emConsulta || raizScooby == null || cameraAlvo == null || !cameraAlvo.enabled) return;
        // O callback por camera e intencional: executa apos controladores de posicao.
        emConsulta = true;
        try
        {
            if (Time.unscaledTime >= proximaVarredura)
            {
                SincronizarGeometriaEstatica(false);
                proximaVarredura = Time.unscaledTime + intervaloVarredura;
            }
            AtualizarTransformProxies();
            AtualizarCorpo(false);
            Physics.SyncTransforms();
            // Em esconderijos, uma mecanica pode mover a mesma camera para DENTRO
            // do bau. Nao interferir nesse modo intencional nem tornar a camera
            // invisivel. Ao voltar aos olhos normais, recupera ponto seguro.
            if (respeitarCameraDeEsconderijo && acompanharAncora && ancoraOcularExterna != null &&
                Vector3.Distance(transform.position, ancoraOcularExterna.position) > distanciaDesvioCameraEspecial)
            {
                cameraEspecialAtiva = true;
                temPosicaoSegura = false;
                return;
            }
            if (cameraEspecialAtiva) { cameraEspecialAtiva = false; temPosicaoSegura = false; }
            // Near pequeno evita cortar a face superficial quando a lente esta proxima.
            cameraAlvo.nearClipPlane = Mathf.Min(cameraAlvo.nearClipPlane, nearClipMaximo);
            Vector3 desejada = acompanharAncora && ancoraOcularExterna != null ? ancoraOcularExterna.position : transform.position;

            if (ultimoQuadro != Time.frameCount && Vector3.Distance(ultimaPosicaoRaiz, raizScooby.position) > 2f)
            {
                // Em respawn/teleporte, nao reutilizar a posicao de outro aposento.
                temPosicaoSegura = EncontrarPosicaoLivre(desejada, out ultimaSegura);
            }
            ultimaPosicaoRaiz = raizScooby.position;

            if (!temPosicaoSegura)
            {
                if (EncontrarPosicaoLivre(desejada, out Vector3 encontrada))
                { ultimaSegura = encontrada; temPosicaoSegura = true; }
                else
                {
                    if (avisos++ < 3)
                        Debug.LogError("[SR51] Lente nao tem ponto externo verificavel; corrija a ancora ocular.", this);
                    // Falhar sem transportar o jogador/camera arbitrariamente ao mapa.
                    return;
                }
            }

            Vector3 inicio = ultimaSegura;
            Vector3 delta = desejada - inicio;
            Vector3 permitida = desejada;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                float comprimento = delta.magnitude;
                Vector3 direcao = delta / comprimento;
                float passo = Mathf.Min(comprimento, alcanceMovimentoLente);
                // Nunca ultrapassar objetos num teleporte de camera (exceto
                // respawn real de Scooby, ja tratado no inicio do quadro).
                permitida = inicio + direcao * passo;
                if (fisicaPrivada.SphereCast(inicio, raioLente, direcao,
                        out RaycastHit hit, passo, ~0, QueryTriggerInteraction.Ignore))
                {
                    permitida = inicio + direcao * Mathf.Max(0f, hit.distance - 0.008f);
                    recusas++;
                }
            }
            if (!PosicaoLivre(permitida))
            {
                if (EncontrarPosicaoLivre(permitida, out Vector3 livre)) permitida = livre;
                else { permitida = inicio; recusas++; }
            }
            if (PosicaoLivre(permitida)) { ultimaSegura = permitida; transform.position = permitida; }
            else transform.position = inicio;
            ultimoQuadro = Time.frameCount;
        }
        finally { emConsulta = false; }
    }

    private bool PosicaoLivre(Vector3 p)
    {
        if (!fisicaPrivada.IsValid()) return false;
        int n = fisicaPrivada.OverlapSphere(p, raioLente, sobrepostos, ~0, QueryTriggerInteraction.Ignore);
        // Se buffer lotar, conservador: nao autorizar.
        return n == 0;
    }

    private bool EncontrarPosicaoLivre(Vector3 alvo, out Vector3 livre)
    {
        if (PosicaoLivre(alvo)) { livre = alvo; return true; }
        Vector3 cima = raizScooby != null ? raizScooby.up : Vector3.up;
        Vector3 frente = raizScooby != null ? raizScooby.forward : Vector3.forward;
        Vector3 direita = raizScooby != null ? raizScooby.right : Vector3.right;
        // Testa deslocamentos MINIMOS fora da pele, sem mudar corpo nem rig.
        Vector3[] dirs = { cima, frente, -frente, direita, -direita, (cima + frente).normalized,
                           (cima - frente).normalized, (cima + direita).normalized, (cima - direita).normalized };
        for (int j = 1; j <= 18; j++)
        {
            float distancia = 0.018f * j;
            foreach (Vector3 dir in dirs)
            {
                Vector3 candidato = alvo + dir * distancia;
                if (PosicaoLivre(candidato)) { livre = candidato; return true; }
            }
        }
        livre = alvo;
        return false;
    }

    private void SincronizarGeometriaEstatica(bool primeira)
    {
        MeshRenderer[] objetos = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        int criados = 0;
        foreach (MeshRenderer visual in objetos)
        {
            if (visual == null || !visual.enabled || !visual.gameObject.activeInHierarchy) continue;
            if (visual.gameObject.scene == cenaPrivada) continue;
            if (raizScooby != null && visual.transform.IsChildOf(raizScooby)) continue;
            if (proxies.Count >= limiteProxies)
            {
                if (avisos++ < 3) Debug.LogWarning("[SR51] Limite de proxies atingido; " +
                    "reduza o raio de carregamento ou divida a cena. Nem toda geometria sera protegida.", this);
                break;
            }
            if (Vector3.Distance(visual.bounds.ClosestPoint(transform.position), transform.position) > raioCarregamentoGeometria) continue;
            if (fontesRegistradas.Contains(visual.GetScoobyRuntimeKey66())) continue;
            MeshFilter filtro = visual.GetComponent<MeshFilter>();
            if (filtro == null || filtro.sharedMesh == null) continue;
            try
            {
                Proxy proxy = CriarProxy(visual.transform, filtro.sharedMesh, "SR51_Visual_" + visual.name);
                if (proxy != null) { fontesRegistradas.Add(visual.GetScoobyRuntimeKey66()); criados++; }
            }
            catch (Exception ex)
            {
                if (avisos++ < 10)
                    Debug.LogWarning("[SR51] Nao foi possivel proteger visual '" + visual.name + "': " + ex.Message, visual);
            }
        }
        if (diagnostico && criados > 0) Debug.Log("[SR51] Novos objetos visualmente protegidos: " + criados, this);
    }

    private Proxy CriarProxy(Transform fonte, Mesh mesh, string nome)
    {
        if (!cenaPrivada.IsValid() || mesh == null) return null;
        GameObject go = new GameObject(nome);
        // Criado como ROOT e movido para outra physics scene: nao participa de colisao de gameplay.
        SceneManager.MoveGameObjectToScene(go, cenaPrivada);
        go.transform.SetPositionAndRotation(fonte.position, fonte.rotation);
        go.transform.localScale = fonte.lossyScale;
        MeshCollider col = go.AddComponent<MeshCollider>();
        col.convex = false;
        col.isTrigger = false;
        col.sharedMesh = mesh;
        Proxy proxy = new Proxy { fonte = fonte, collider = col, pos = fonte.position,
                                  rot = fonte.rotation, escala = fonte.lossyScale };
        proxies.Add(proxy);
        return proxy;
    }

    private void CriarProxyCorpo()
    {
        if (malhaScooby == null) return;
        meshAnimada = new Mesh { name = "SR51_Scooby_Deformado_SomenteColisaoCam" };
        GameObject go = new GameObject("SR51_Scooby_Superficie_Animada");
        SceneManager.MoveGameObjectToScene(go, cenaPrivada);
        go.transform.SetPositionAndRotation(malhaScooby.transform.position, malhaScooby.transform.rotation);
        go.transform.localScale = Vector3.one;
        MeshCollider col = go.AddComponent<MeshCollider>();
        col.convex = false;
        col.isTrigger = false;
        corpoProxy = new Proxy { fonte = malhaScooby.transform, collider = col,
                                pos = go.transform.position, rot = go.transform.rotation,
                                escala = Vector3.one, eCorpo = true };
        proxies.Add(corpoProxy);
    }

    private void AtualizarCorpo(bool forcar)
    {
        if (corpoProxy == null || malhaScooby == null) return;
        if (!forcar && Time.unscaledTime < proximoBake) return;
        proximoBake = Time.unscaledTime + intervaloBakeCorpo;
        try
        {
            // BakeMesh(false) inclui a escala do renderizador; proxy fica em escala 1.
            malhaScooby.BakeMesh(meshAnimada, false);
            corpoProxy.collider.sharedMesh = null;
            corpoProxy.collider.sharedMesh = meshAnimada;
        }
        catch (Exception ex)
        {
            if (avisos++ < 5) Debug.LogWarning("[SR51] Nao foi possivel atualizar colisao visual animada: " + ex.Message, this);
        }
    }

    private void AtualizarTransformProxies()
    {
        foreach (Proxy p in proxies)
        {
            if (p.fonte == null || p.collider == null) continue;
            Vector3 pos = p.fonte.position;
            Quaternion rot = p.fonte.rotation;
            Vector3 escala = p.eCorpo ? Vector3.one : p.fonte.lossyScale;
            if ((p.pos - pos).sqrMagnitude < 0.00000001f && Quaternion.Angle(p.rot, rot) < .01f &&
                (p.escala - escala).sqrMagnitude < 0.00000001f) continue;
            p.collider.transform.SetPositionAndRotation(pos, rot);
            p.collider.transform.localScale = escala;
            p.pos = pos; p.rot = rot; p.escala = escala;
        }
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AntesDeRenderizarSRP;
        Camera.onPreCull -= AntesDeRenderizarBuiltin;
        DestruirProxyScene();
    }

    private void OnDestroy() { DestruirProxyScene(); }

    private void DestruirProxyScene()
    {
        pronto = false;
        if (cenaPrivada.IsValid() && cenaPrivada.isLoaded)
            SceneManager.UnloadSceneAsync(cenaPrivada);
        cenaPrivada = default(Scene);
        fisicaPrivada = default(PhysicsScene);
        proxies.Clear(); fontesRegistradas.Clear();
        corpoProxy = null;
        if (meshAnimada != null) { Destroy(meshAnimada); meshAnimada = null; }
        temPosicaoSegura = false;
    }
}
