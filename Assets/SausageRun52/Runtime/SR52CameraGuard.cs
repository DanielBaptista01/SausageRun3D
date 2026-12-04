using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SausageRun52
{
    /// <summary>
    /// Camera-only safety system. NEVER modifies gameplay colliders or player movement.
    /// Keeps a continuous, swept camera lens outside visual surfaces in a PRIVATE
    /// physics scene. Its copies of static visual surfaces are double sided.
    /// The original renderers, materials, rig and animation remain unchanged.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class SR52CameraGuard : MonoBehaviour
    {
        [Header("Origem dos olhos")]
        public Transform scooby;
        public Transform olhoNoOssoCabeca;
        public SkinnedMeshRenderer modeloScooby;
        [Header("Tolerancias em unidades da cena")]
        [Range(0.01f, 0.12f)] public float margem = 0.015f;
        [Range(2f, 40f)] public float raioInspecao = 20f;
        [Range(50, 5000)] public int maximoObjetos = 1800;
        [Range(0.25f, 5f)] public float intervaloNovosObjetos = 1.5f;
        [Header("Cameras especiais: baus, menus ou cinematica")]
        public bool permitirCameraEspecialPorDistancia = true;
        [Range(0.5f, 2f)] public float distanciaCameraEspecial = 0.8f;
        [Header("Diagnostico")]
        public bool logarProblemas = true;
        public bool ocultarCenaSeLenteInvalida = true;
        public bool mostrarIndicadorNoJogo = false;

        [Tooltip("Um script de bau/cinematica pode ativar esta opcao ao assumir a camera.")]
        public bool cameraEspecialAtiva;
        public void DefinirCameraEspecial(bool ativa) { cameraEspecialAtiva = ativa; if (ativa) seguro = false; }

        public int TotalProxies { get { return copias.Count; } }
        public int Bloqueios { get { return bloqueios; } }
        public int ObjetosSemProtecao { get { return semProtecao; } }
        public bool PosicaoConfiavel { get { return seguro; } }

        private sealed class Proxy
        {
            public Transform origem;
            public MeshCollider collider;
            public Mesh meshProprio;
            public bool animado;
            public SkinnedMeshRenderer rendererAnimado;
            public Mesh meshBake;
            // Arrays na orientacao ORIGINAL da malha, sem as faces duplicadas
            // do colisor. Sao usados somente para o teste de volume fechado.
            public Vector3[] verticesOriginais;
            public int[] triangulosOriginais;
        }
        private readonly List<Proxy> copias = new List<Proxy>();
        // Identidade por referencia dos componentes: preserva unicidade de cada
        // Renderer sem chamar a API GetInstanceID, removida no Unity 6.6.
        private readonly HashSet<Renderer> registrados = new HashSet<Renderer>();
        private readonly HashSet<Renderer> falhasRegistradas = new HashSet<Renderer>();
        private readonly Collider[] contatos = new Collider[128];
        private Scene cenaPrivada;
        private PhysicsScene fisica;
        private Camera lente;
        private Proxy corpo;
        private Mesh bakeTemporario;
        private Vector3 ultimoPonto;
        private Vector3 ultimaRaiz;
        private bool pronto, seguro, consultando, modoEspecial;
        private int quadroCorpo = -1, quadroAplicado = -1, bloqueios, semProtecao, avisos;
        private float proximaBusca;
        private float raioEfetivo;
        private bool mascaraSegurancaAplicada;
        private int mascaraAntes;
        private CameraClearFlags limpezaAntes;
        private Color fundoAntes;

        private void OnEnable()
        {
            lente = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += InicioCameraURP;
            RenderPipelineManager.endCameraRendering += FimCameraURP;
            Camera.onPreCull += InicioCameraBuiltin;
            Camera.onPostRender += FimCameraBuiltin;
        }

        private void Start()
        {
            if (scooby == null || olhoNoOssoCabeca == null || modeloScooby == null)
            {
                Debug.LogError("[SR52] Referencias incompletas. Corrija no instalador; nenhuma nova posicao sera inventada.", this);
                enabled = false;
                return;
            }
            try
            {
                // A Etapa 52 anterior podia colocar os olhos dezenas de metros
                // longe do Scooby devido a dupla aplicacao de escala. Nao iniciar
                // o sistema se a ancora foi gravada incorretamente.
                float diagonal = modeloScooby.bounds.size.magnitude;
                float distancia = Vector3.Distance(olhoNoOssoCabeca.position, modeloScooby.bounds.ClosestPoint(olhoNoOssoCabeca.position));
                if (diagonal > 0.0001f && distancia > Mathf.Max(.65f, diagonal * .85f))
                {
                    Debug.LogError("[SR52B] Ancora ocular fora do Scooby: " + distancia.ToString("F2") +
                        " unidades de distancia da malha. Execute Sausage Run > 52B RECUPERAR CAMERA antes do Play Mode.", this);
                    enabled = false;
                    return;
                }
                cenaPrivada = SceneManager.CreateScene("SR52_Camera_Somente_" + Guid.NewGuid().ToString("N"),
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                fisica = cenaPrivada.GetPhysicsScene();
                if (!fisica.IsValid()) throw new InvalidOperationException("PhysicsScene privada invalida.");
                bakeTemporario = new Mesh { name = "SR52_Bake_Provisiorio" };
                CriarEstatica();
                CriarCorpoAnimado();
                CriarOutrosAnimados();
                Sincronizar(true);
                CalcularRaio();
                Vector3 alvo = olhoNoOssoCabeca.position;
                // No fallback that jumps the player/camera to random parts of the map.
                seguro = EstaLivre(alvo);
                ultimoPonto = alvo;
                ultimaRaiz = scooby.position;
                pronto = true;
                if (!seguro) Debug.LogError("[SR52] Lente inicial toca uma superficie: REFAZER A CALIBRACAO. " +
                    "A protecao nao pode declarar a posicao segura.", this);
                if (semProtecao > 0) Debug.LogWarning("[SR52] Existem " + semProtecao +
                    " objetos sem proxy; esta instalacao NAO assegura cobertura completa.", this);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                DesligarTudo();
                enabled = false;
            }
        }

        private void CalcularRaio()
        {
            // Circumscribed sphere includes the full near-plane rectangle, not
            // merely the camera center. No artificial reduction of near clip.
            float n = Mathf.Max(0.005f, lente.nearClipPlane);
            float tan = Mathf.Tan(lente.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float a = Mathf.Max(0.1f, lente.aspect);
            raioEfetivo = Mathf.Max(0.03f, n * Mathf.Sqrt(1f + tan * tan * (1f + a * a)) + margem);
        }

        private static Mesh DuasFaces(Mesh original)
        {
            Vector3[] vertices = original.vertices;
            int[] indices = original.triangles;
            if (vertices == null || vertices.Length == 0 || indices == null || indices.Length == 0) return null;
            Mesh mesh = new Mesh { name = "SR52_Proxy_DuasFaces" };
            mesh.indexFormat = vertices.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            int[] duplo = new int[indices.Length * 2];
            Array.Copy(indices, duplo, indices.Length);
            for (int i = 0; i < indices.Length; i += 3)
            {
                duplo[indices.Length + i] = indices[i];
                duplo[indices.Length + i + 1] = indices[i + 2];
                duplo[indices.Length + i + 2] = indices[i + 1];
            }
            mesh.triangles = duplo;
            mesh.bounds = original.bounds;
            return mesh;
        }

        private Proxy Criar(Transform origem, Mesh geometria, bool animado, bool geraDuasFaces)
        {
            if (geometria == null || !cenaPrivada.IsValid()) return null;
            Mesh propria = null;
            try
            {
                if (geraDuasFaces) propria = DuasFaces(geometria);
                if (geraDuasFaces && propria == null) return null;
                GameObject go = new GameObject("SR52_ColisaoSomenteCamera");
                SceneManager.MoveGameObjectToScene(go, cenaPrivada);
                go.transform.SetPositionAndRotation(origem.position, origem.rotation);
                go.transform.localScale = origem.lossyScale;
                MeshCollider col = go.AddComponent<MeshCollider>();
                col.convex = false;
                col.isTrigger = false;
                col.sharedMesh = propria != null ? propria : geometria;
                if (col.sharedMesh == null) { Destroy(go); if (propria != null) Destroy(propria); return null; }
                Proxy p = new Proxy {
                    origem = origem, collider = col, meshProprio = propria, animado = animado,
                    verticesOriginais = animado ? null : geometria.vertices,
                    triangulosOriginais = animado ? geometria.triangles : null
                };
                copias.Add(p);
                return p;
            }
            catch (Exception)
            {
                if (propria != null) Destroy(propria);
                throw;
            }
        }

        private void CriarOutrosAnimados()
        {
            // Includes Maria and other animated world models. Only their collider
            // copies are affected; original animation/physics remains untouched.
            foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r == modeloScooby) continue;
                if (r.transform.IsChildOf(scooby) || r.gameObject.scene == cenaPrivada) continue;
                if (registrados.Contains(r)) continue;
                if (Vector3.Distance(r.bounds.ClosestPoint(scooby.position), scooby.position) > raioInspecao) continue;
                if (copias.Count >= maximoObjetos) { if (falhasRegistradas.Add(r)) semProtecao++; continue; }
                Mesh bake = new Mesh { name = "SR52_Bake_Animado" };
                try
                {
                    r.BakeMesh(bake, true);
                    Proxy proxy = Criar(r.transform, bake, true, true);
                    if (proxy != null)
                    {
                        proxy.rendererAnimado = r;
                        proxy.meshBake = bake;
                        registrados.Add(r);
                    }
                    else
                    {
                        Destroy(bake);
                        if (falhasRegistradas.Add(r)) semProtecao++;
                    }
                }
                catch (Exception e)
                {
                    Destroy(bake);
                    if (falhasRegistradas.Add(r)) semProtecao++;
                    if (avisos++ < 8) Debug.LogWarning("[SR52] Skinned Mesh sem proxy: " + r.name + ": " + e.Message, r);
                }
            }
        }

        private void CriarEstatica()
        {
            // All enabled MeshRenderers, including props created by earlier stages.
            foreach (MeshRenderer visual in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (visual == null || !visual.enabled || !visual.gameObject.activeInHierarchy) continue;
                if (visual.transform.IsChildOf(scooby) || visual.gameObject.scene == cenaPrivada) continue;
                if (Vector3.Distance(visual.bounds.ClosestPoint(scooby.position), scooby.position) > raioInspecao) continue;
                if (registrados.Contains(visual)) continue;
                if (copias.Count >= maximoObjetos) { if (falhasRegistradas.Add(visual)) semProtecao++; continue; }
                MeshFilter mf = visual.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) { if (falhasRegistradas.Add(visual)) semProtecao++; continue; }
                try
                {
                    // A non-readable mesh cannot be mirrored safely; it is explicitly
                    // reported as uncovered, never silently accepted as protected.
                    if (!mf.sharedMesh.isReadable) { if (falhasRegistradas.Add(visual)) semProtecao++; continue; }
                    if (Criar(visual.transform, mf.sharedMesh, false, true) != null)
                        registrados.Add(visual);
                    else if (falhasRegistradas.Add(visual)) semProtecao++;
                }
                catch (Exception e)
                {
                    if (falhasRegistradas.Add(visual)) semProtecao++;
                    if (avisos++ < 8) Debug.LogWarning("[SR52] Mesh sem proxy: " + visual.name + " | " + e.Message, visual);
                }
            }
        }

        private void CriarCorpoAnimado()
        {
            if (modeloScooby == null) throw new InvalidOperationException("Scooby sem SkinnedMeshRenderer.");
            modeloScooby.BakeMesh(bakeTemporario, true);
            corpo = Criar(modeloScooby.transform, bakeTemporario, true, true);
            if (corpo != null) {
                corpo.rendererAnimado = modeloScooby;
                corpo.meshBake = bakeTemporario;
                corpo.triangulosOriginais = bakeTemporario.triangles;
                corpo.verticesOriginais = bakeTemporario.vertices;
            }
            if (corpo == null) throw new InvalidOperationException("Malha animada Scooby nao pode formar proxy.");
        }

        private void Sincronizar(bool forcarCorpo)
        {
            foreach (Proxy p in copias)
            {
                if (p.origem == null || p.collider == null) continue;
                Transform t = p.collider.transform;
                if (t.position != p.origem.position || t.rotation != p.origem.rotation)
                    t.SetPositionAndRotation(p.origem.position, p.origem.rotation);
                Vector3 s = p.origem.lossyScale;
                if ((t.localScale - s).sqrMagnitude > 0.000001f) t.localScale = s;
            }
            if (forcarCorpo || quadroCorpo != Time.frameCount)
            {
                quadroCorpo = Time.frameCount;
                foreach (Proxy p in copias)
                {
                    if (!p.animado || p.rendererAnimado == null || p.meshBake == null || p.meshProprio == null) continue;
                    try
                    {
                        p.rendererAnimado.BakeMesh(p.meshBake, true);
                        if (p.meshProprio.vertexCount != p.meshBake.vertexCount)
                            throw new InvalidOperationException("A topologia da malha animada mudou.");
                        p.collider.sharedMesh = null;
                        Vector3[] novaPos = p.meshBake.vertices;
                        p.meshProprio.vertices = novaPos;
                        p.verticesOriginais = novaPos;
                        p.meshProprio.bounds = p.meshBake.bounds;
                        p.collider.sharedMesh = p.meshProprio;
                    }
                    catch (Exception ex)
                    {
                        seguro = false;
                        if (avisos++ < 6) Debug.LogError("[SR52] Erro de malha animada " + p.rendererAnimado.name + ": " + ex.Message, this);
                    }
                }
            }
            Physics.SyncTransforms();
        }

        // Um OverlapSphere testa a INTERSECCAO com uma superficie, mas nao
        // garante perceber uma lente ja colocada DENTRO de uma malha fechada.
        // O Scooby usa uma malha unica. Este segundo teste usa os triangulos
        // originais deformados, sem as faces duplicadas pelo colisor.
        private static bool IntersecaoRayTri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a;
            Vector3 p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-9f) return false;
            float inv = 1f / det;
            Vector3 delta = o - a;
            float u = Vector3.Dot(delta, p) * inv;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(delta, e1);
            float v = Vector3.Dot(d, q) * inv;
            if (v < 0f || u + v > 1f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 1e-5f;
        }

        private bool DentroCorpo(Vector3 posMundo)
        {
            if (corpo == null || corpo.collider == null || corpo.verticesOriginais == null ||
                corpo.triangulosOriginais == null) return false;
            if (!corpo.collider.bounds.Contains(posMundo)) return false;
            Vector3 local = corpo.collider.transform.InverseTransformPoint(posMundo);
            Vector3[] vertices = corpo.verticesOriginais;
            int[] indices = corpo.triangulosOriginais;
            // Dois raios obliquos reduzem ambiguidades quando o olho esta em
            // uma borda do mesh. Em modelo aberto o teste nao e conclusivo.
            Vector3 d1 = new Vector3(.411f, .613f, .677f).normalized;
            Vector3 d2 = new Vector3(-.571f, .499f, .651f).normalized;
            int cont1 = 0, cont2 = 0;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                int ia = indices[i], ib = indices[i + 1], ic = indices[i + 2];
                if (ia < 0 || ib < 0 || ic < 0 || ia >= vertices.Length || ib >= vertices.Length || ic >= vertices.Length) continue;
                Vector3 a = vertices[ia], b = vertices[ib], c = vertices[ic];
                float dist;
                if (IntersecaoRayTri(local, d1, a, b, c, out dist)) cont1++;
                if (IntersecaoRayTri(local, d2, a, b, c, out dist)) cont2++;
            }
            return (cont1 % 2 == 1) && (cont2 % 2 == 1);
        }

        private bool EstaLivre(Vector3 p)
        {
            if (!fisica.IsValid()) return false;
            int n = fisica.OverlapSphere(p, raioEfetivo, contatos, ~0, QueryTriggerInteraction.Ignore);
            if (n > 0) return false;
            if (DentroCorpo(p)) return false;
            return true;
        }

        private void LateUpdate() { Proteger(); }
        private void InicioCameraBuiltin(Camera cam)
        {
            if (GraphicsSettings.currentRenderPipeline != null || cam != lente) return;
            Proteger();
            AplicarMascaraDeSeguranca();
        }
        private void FimCameraBuiltin(Camera cam)
        {
            if (GraphicsSettings.currentRenderPipeline == null && cam == lente) RestaurarMascara();
        }
        private void InicioCameraURP(ScriptableRenderContext context, Camera cam)
        {
            if (GraphicsSettings.currentRenderPipeline == null || cam != lente) return;
            Proteger();
            AplicarMascaraDeSeguranca();
        }
        private void FimCameraURP(ScriptableRenderContext context, Camera cam)
        {
            if (GraphicsSettings.currentRenderPipeline != null && cam == lente) RestaurarMascara();
        }
        private void AplicarMascaraDeSeguranca()
        {
            if (mascaraSegurancaAplicada || !ocultarCenaSeLenteInvalida || !pronto || seguro || modoEspecial) return;
            mascaraAntes = lente.cullingMask;
            limpezaAntes = lente.clearFlags;
            fundoAntes = lente.backgroundColor;
            lente.cullingMask = 0;
            lente.clearFlags = CameraClearFlags.SolidColor;
            lente.backgroundColor = new Color(.055f, .065f, .08f, 1f);
            mascaraSegurancaAplicada = true;
        }
        private void RestaurarMascara()
        {
            if (!mascaraSegurancaAplicada || lente == null) return;
            lente.cullingMask = mascaraAntes;
            lente.clearFlags = limpezaAntes;
            lente.backgroundColor = fundoAntes;
            mascaraSegurancaAplicada = false;
        }

        private void Proteger()
        {
            if (!pronto || consultando || lente == null || !lente.enabled || olhoNoOssoCabeca == null) return;
            consultando = true;
            try
            {
                // A chest can temporarily own the camera. A large displacement
                // should not forcibly drag it out of its hiding state.
                if (cameraEspecialAtiva || (permitirCameraEspecialPorDistancia &&
                    Vector3.Distance(transform.position, olhoNoOssoCabeca.position) > distanciaCameraEspecial &&
                    Vector3.Distance(ultimoPonto, olhoNoOssoCabeca.position) < 0.45f &&
                    Vector3.Distance(scooby.position, ultimaRaiz) < 0.8f))
                {
                    modoEspecial = true;
                    seguro = false;
                    return;
                }
                if (modoEspecial) { modoEspecial = false; seguro = false; }
                if (Time.unscaledTime >= proximaBusca)
                {
                    CriarEstatica();
                    CriarOutrosAnimados();
                    proximaBusca = Time.unscaledTime + intervaloNovosObjetos;
                }
                CalcularRaio();
                Sincronizar(false);
                Vector3 desejada = olhoNoOssoCabeca.position;
                // Respawn / teleport: rebase only onto a VERIFIED free surface.
                if ((scooby.position - ultimaRaiz).sqrMagnitude > 2.25f)
                {
                    seguro = EstaLivre(desejada);
                    if (seguro) ultimoPonto = desejada;
                }
                ultimaRaiz = scooby.position;
                if (!seguro)
                {
                    // At startup or after a teleport, fail closed; no random search
                    // to another side of a model, no camera teleport above the map.
                    if (!EstaLivre(desejada))
                    {
                        if (logarProblemas && avisos++ < 5)
                            Debug.LogWarning("[SR52] Posicao ocular nao segura. Revise a calibracao; posicao nova recusada.", this);
                        return;
                    }
                    ultimoPonto = desejada;
                    seguro = true;
                }
                Vector3 delta = desejada - ultimoPonto;
                Vector3 permitida = desejada;
                float comprimento = delta.magnitude;
                if (comprimento > 0.0001f)
                {
                    Vector3 direcao = delta / comprimento;
                    if (fisica.SphereCast(ultimoPonto, raioEfetivo, direcao, out RaycastHit hit,
                        comprimento, ~0, QueryTriggerInteraction.Ignore))
                    {
                        permitida = ultimoPonto + direcao * Mathf.Max(0f, hit.distance - margem);
                        bloqueios++;
                    }
                }
                if (!EstaLivre(permitida))
                {
                    permitida = ultimoPonto;
                    bloqueios++;
                }
                if (EstaLivre(permitida))
                {
                    ultimoPonto = permitida;
                    transform.position = permitida;
                }
                else
                {
                    seguro = false;
                    if (logarProblemas && avisos++ < 5)
                        Debug.LogError("[SR52] A malha animada alcancou a lente. Recalibre olhos no osso Head.", this);
                }
                quadroAplicado = Time.frameCount;
            }
            finally { consultando = false; }
        }

        private void OnGUI()
        {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

            if (!mostrarIndicadorNoJogo || !Application.isPlaying) return;
            SRV273Proxy_78271D2F31CB00.Label("SRV273Proxy_78271D2F31CB00_506_0", new Rect(10, 280, 480, 48), "SR52 lente: " + (seguro ? "SEGURA" : "SEM CONFIRMACAO") +
                " | superficies: " + copias.Count + " | sem proxy: " + semProtecao + " | bloqueios: " + bloqueios);
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= InicioCameraURP;
            RenderPipelineManager.endCameraRendering -= FimCameraURP;
            Camera.onPreCull -= InicioCameraBuiltin;
            Camera.onPostRender -= FimCameraBuiltin;
            RestaurarMascara();
            DesligarTudo();
        }
        private void OnDestroy() { DesligarTudo(); }
        private void DesligarTudo()
        {
            pronto = false; seguro = false;
            if (cenaPrivada.IsValid() && cenaPrivada.isLoaded)
                SceneManager.UnloadSceneAsync(cenaPrivada);
            cenaPrivada = default(Scene);
            foreach (Proxy p in copias)
            {
                if (p.meshProprio != null) Destroy(p.meshProprio);
                if (p.meshBake != null && p.meshBake != bakeTemporario) Destroy(p.meshBake);
            }
            copias.Clear(); registrados.Clear(); falhasRegistradas.Clear(); corpo = null;
            if (bakeTemporario != null) { Destroy(bakeTemporario); bakeTemporario = null; }
        }
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_78271D2F31CB00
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

