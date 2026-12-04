using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SausageRun53
{
    /// <summary>
    /// Camera-only guard. Uses an isolated PhysicsScene; never touches gameplay colliders.
    /// A bad eye/surface intersection fails closed (dark camera), not through a model.
    /// Requires calibration by SR53Installer; does not turn the player's WASD or mouse.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(31999)]
    public sealed class SR53CameraExteriorGuard : MonoBehaviour
    {
        public Transform raizScooby;
        public Transform ancoraOlhos;
        public SkinnedMeshRenderer malhaScooby;
        public bool protegerCenario = true;
        public bool protegerScooby = true;
        public bool mostrarDiagnostico;
        public bool ocultarVisaoInsegura = true;
        [Min(1f)] public float alcanceDosModelos = 12f;
        [Range(.003f, .05f)] public float folga = .012f;
        [Range(.1f, 2f)] public float intervaloDescoberta = .75f;
        [Min(100)] public int maximoModelos = 1700;
        [Tooltip("Ative via scripts de bau/cinematica quando controlarem temporariamente a camera.")]
        public bool cameraEspecialAtiva;
        [Tooltip("Suspende automaticamente quando outro sistema move a camera para longe dos olhos (ex. bau).")]
        public bool detectarCameraEspecial = false;
        [Min(.2f)] public float deslocamentoEspecial = .9f;

        public int ModelosProtegidos { get { return proxies.Count; } }
        public int ModelosComAproximacao { get { return aproximacoes; } }
        public bool Segura { get { return posicaoValida && !falhaCobertura; } }
        public string Estado { get { return estado; } }

        private sealed class Proxy
        {
            public Transform origem;
            public Renderer renderer;
            public GameObject objeto;
            public MeshCollider colisor;
            public BoxCollider caixa;
            public Mesh geometriaFrente;
            public Mesh geometriaTras;
            public SkinnedMeshRenderer pele;
            public Mesh bake;
            public Mesh meshColisao;
            public Vector3[] vertices;
            public int[] indices;
            public bool corpo;
        }
        private readonly List<Proxy> proxies = new List<Proxy>(256);
        private readonly HashSet<Renderer> conhecidos = new HashSet<Renderer>();
        private readonly Collider[] sobreposicoes = new Collider[256];
        private readonly List<float> distancias = new List<float>(48);
        private PhysicsScene mundoPrivado;
        private Scene cenaPrivada;
        private Camera cameraOlhos;
        private Proxy proxyCorpo;
        private bool pronto, posicaoValida, falhaCobertura, renderEscuro, emCameraEspecial;
        private int aproximacoes, avisos, frameAtualizado = -1;
        private float proximaVarredura, raioLente;
        private Vector3 ultimoValido, ultimaRaiz;
        private string estado = "Aguardando inicializacao";
        private int mascaraOriginal;
        private CameraClearFlags flagsOriginal;
        private Color corOriginal;

        public void DefinirCameraEspecial(bool ativa) { cameraEspecialAtiva = ativa; }

        private void OnEnable()
        {
            cameraOlhos = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += AoIniciarURP;
            RenderPipelineManager.endCameraRendering += AoTerminarURP;
            Camera.onPreCull += AoIniciarBuiltin;
            Camera.onPostRender += AoTerminarBuiltin;
        }

        private void Start()
        {
            if (!raizScooby || !ancoraOlhos || !malhaScooby)
            {
                Debug.LogError("[SR53] Referencias de camera incompletas. Protecao em modo BLOQUEADO; configure no instalador.", this);
                pronto = false; posicaoValida = false; falhaCobertura = true;
                return;
            }
            try
            {
                cenaPrivada = SceneManager.CreateScene("SR53_FisicaSomenteCamera_" + Guid.NewGuid().ToString("N"),
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                mundoPrivado = cenaPrivada.GetPhysicsScene();
                if (!mundoPrivado.IsValid()) throw new InvalidOperationException("PhysicsScene indisponivel");
                Descobrir();
                CalcularRaio();
                Sincronizar();
                ultimaRaiz = raizScooby.position;
                ultimoValido = ancoraOlhos.position;
                Vector3 inicialSegura;
                posicaoValida = TentarRecuperacaoCurta(ultimoValido, out inicialSegura);
                if (posicaoValida) ultimoValido = inicialSegura;
                pronto = true;
                estado = posicaoValida ? "OLHOS EXTERNOS" : "OLHOS INSEGUROS NA INICIALIZACAO";
                if (!posicaoValida)
                    Debug.LogError("[SR53] Posicao ocular inicial atravessa superficie. Camera bloqueada: recalibre pelo instalador 53.", this);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                estado = "FALHA AO CRIAR PROTECAO";
                // Never leave a partially set-up guard claiming protection.
                pronto = false; posicaoValida = false; falhaCobertura = true;
            }
        }

        private void CalcularRaio()
        {
            float near = Mathf.Max(.005f, cameraOlhos.nearClipPlane);
            float t = Mathf.Tan(Mathf.Clamp(cameraOlhos.fieldOfView, 1f, 170f) * Mathf.Deg2Rad * .5f);
            float a = Mathf.Max(.1f, cameraOlhos.aspect);
            raioLente = Mathf.Max(.018f, near * Mathf.Sqrt(1f + t * t * (1 + a * a)) + folga);
        }

        private static Mesh Espelho(Mesh fonte)
        {
            Mesh resultado = new Mesh { name = "SR53_FacesTras" };
            resultado.indexFormat = fonte.vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            resultado.vertices = fonte.vertices;
            int[] triangulos = fonte.triangles;
            for (int i = 0; i < triangulos.Length; i += 3)
            {
                int t = triangulos[i + 1]; triangulos[i + 1] = triangulos[i + 2]; triangulos[i + 2] = t;
            }
            resultado.triangles = triangulos;
            resultado.RecalculateBounds();
            return resultado;
        }

        private Proxy Criar(Renderer visual, Mesh malha, bool espelhar, bool corpo = false)
        {
            if (!visual || !malha) return null;
            Proxy p = new Proxy { origem = visual.transform, renderer = visual, corpo = corpo };
            GameObject go = new GameObject("SR53_ProxySomenteCamera_" + visual.name);
            SceneManager.MoveGameObjectToScene(go, cenaPrivada);
            p.objeto = go;
            go.transform.SetPositionAndRotation(p.origem.position, p.origem.rotation);
            go.transform.localScale = p.origem.lossyScale;
            p.colisor = go.AddComponent<MeshCollider>();
            p.colisor.sharedMesh = malha;
            if (espelhar && malha.isReadable)
            {
                p.geometriaTras = Espelho(malha);
                GameObject re = new GameObject("SR53_ContraFaces");
                re.transform.SetParent(go.transform, false);
                MeshCollider mc = re.AddComponent<MeshCollider>();
                mc.sharedMesh = p.geometriaTras;
            }
            proxies.Add(p);
            return p;
        }

        private void CriarCaixaConservadora(Renderer r)
        {
            // For non-readable meshes, a bounds-based proxy blocks the camera
            // conservatively rather than silently leaving the object unprotected.
            GameObject go = new GameObject("SR53_ProxyBounds_" + r.name);
            SceneManager.MoveGameObjectToScene(go, cenaPrivada);
            go.transform.position = r.bounds.center;
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.size = r.bounds.size;
            proxies.Add(new Proxy { origem = r.transform, renderer = r, objeto = go, caixa = c });
        }

        private void AdicionarPele(SkinnedMeshRenderer r, bool corpo)
        {
            Mesh bake = new Mesh { name = "SR53_Bake_" + r.name };
            // BakeMesh(true) compensates scale. The proxy applies transform.lossyScale once.
            r.BakeMesh(bake, true);
            if (bake.vertexCount < 3) { Destroy(bake); throw new InvalidOperationException("Mesh deformado vazio"); }
            Proxy p = Criar(r, bake, false, corpo);
            if (p == null) { Destroy(bake); throw new InvalidOperationException("Proxy de malha animada nao criado"); }
            p.pele = r;
            p.bake = bake;
            p.meshColisao = bake;
            if (corpo) proxyCorpo = p;
        }

        private void Descobrir()
        {
            if (!raizScooby || !mundoPrivado.IsValid()) return;
            if (protegerScooby && !conhecidos.Contains(malhaScooby))
            {
                AdicionarPele(malhaScooby, true);
                conhecidos.Add(malhaScooby);
            }
            if (!protegerCenario) return;
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy || conhecidos.Contains(r)) continue;
                if (r.transform.IsChildOf(raizScooby) || r.gameObject.scene == cenaPrivada) continue;
                if (Vector3.Distance(r.bounds.ClosestPoint(raizScooby.position), raizScooby.position) > alcanceDosModelos) continue;
                if (proxies.Count >= maximoModelos) { falhaCobertura = true; continue; }
                conhecidos.Add(r);
                MeshFilter mf = r.GetComponent<MeshFilter>();
                try
                {
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable)
                        CriarCaixaConservadora(r);
                    else Criar(r, mf.sharedMesh, true);
                }
                catch (Exception ex)
                {
                    falhaCobertura = true;
                    if (avisos++ < 5) Debug.LogError("[SR53] Objeto sem cobertura: " + r.name + " | " + ex.Message, r);
                }
            }
            foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy || conhecidos.Contains(r)) continue;
                if (r.transform.IsChildOf(raizScooby) || r.gameObject.scene == cenaPrivada) continue;
                if (Vector3.Distance(r.bounds.ClosestPoint(raizScooby.position), raizScooby.position) > alcanceDosModelos) continue;
                if (proxies.Count >= maximoModelos) { falhaCobertura = true; continue; }
                conhecidos.Add(r);
                try { AdicionarPele(r, false); }
                catch (Exception ex)
                {
                    falhaCobertura = true;
                    if (avisos++ < 5) Debug.LogError("[SR53] Outro modelo animado sem protecao: " + r.name + " | " + ex.Message, r);
                }
            }
        }

        private void Sincronizar()
        {
            if (frameAtualizado == Time.frameCount) return;
            frameAtualizado = Time.frameCount;
            foreach (Proxy p in proxies)
            {
                if (p.objeto == null || p.renderer == null) { falhaCobertura = true; continue; }
                bool visivel = p.renderer.enabled && p.renderer.gameObject.activeInHierarchy;
                if (p.objeto.activeSelf != visivel) p.objeto.SetActive(visivel);
                if (!visivel) continue;
                if (p.caixa != null)
                {
                    Bounds b = p.renderer.bounds;
                    p.objeto.transform.position = b.center;
                    p.caixa.size = b.size;
                }
                else if (p.origem != null)
                {
                    p.objeto.transform.SetPositionAndRotation(p.origem.position, p.origem.rotation);
                    p.objeto.transform.localScale = p.origem.lossyScale;
                }
                if (p.pele == null || p.bake == null || p.colisor == null) continue;
                try
                {
                    // Detach before altering a mesh used by MeshCollider.
                    p.colisor.sharedMesh = null;
                    p.pele.BakeMesh(p.bake, true);
                    // Full mesh, no triangle cuts and no renderer replacement.
                    p.colisor.sharedMesh = p.bake;
                }
                catch (Exception ex)
                {
                    falhaCobertura = true;
                    if (avisos++ < 5) Debug.LogError("[SR53] BakeMesh falhou: " + ex.Message, p.pele);
                }
            }
            Physics.SyncTransforms();
        }

        private static bool RaioTri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-8f) return false;
            float inv = 1f / det;
            Vector3 s = o - a;
            float u = inv * Vector3.Dot(s, h);
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = inv * Vector3.Dot(d, q);
            if (v < 0f || u + v > 1f) return false;
            t = inv * Vector3.Dot(e2, q);
            return t > .0001f;
        }

        private bool DentroMalhaDoScooby(Vector3 mundo)
        {
            // Ray parity in original triangle topology: protects against a camera
            // already INSIDE a closed model (where OverlapSphere can be insufficient).
            if (proxyCorpo == null || proxyCorpo.bake == null || proxyCorpo.origem == null) return protegerScooby;
            if (proxyCorpo.renderer != null && !proxyCorpo.renderer.bounds.Contains(mundo)) return false;
            Vector3 local = proxyCorpo.origem.InverseTransformPoint(mundo);
            Mesh mesh = proxyCorpo.bake;
            Vector3[] v = mesh.vertices;
            int[] tris = mesh.triangles;
            Vector3[] raios = {
                new Vector3(.321f, .589f, .742f).normalized,
                new Vector3(-.471f, .633f, .614f).normalized,
                new Vector3(.712f, -.313f, .627f).normalized
            };
            int dentro = 0;
            for (int k = 0; k < raios.Length; k++)
            {
                distancias.Clear();
                for (int j = 0; j < tris.Length; j += 3)
                {
                    float t;
                    if (RaioTri(local, raios[k], v[tris[j]], v[tris[j + 1]], v[tris[j + 2]], out t))
                    {
                        bool duplicado = false;
                        for (int i = 0; i < distancias.Count; i++)
                            if (Mathf.Abs(distancias[i] - t) < .0001f) { duplicado = true; break; }
                        if (!duplicado) distancias.Add(t);
                    }
                }
                if ((distancias.Count & 1) == 1) dentro++;
            }
            return dentro >= 2;
        }

        private bool TentarRecuperacaoCurta(Vector3 alvo, out Vector3 seguro)
        {
            seguro = alvo;
            if (Verificar(alvo)) return true;
            // Small adjustments only. Never teleport above walls or outside the map.
            if (raizScooby == null) return false;
            for (int i = 1; i <= 9; i++)
            {
                float a = i * .015f;
                Vector3 p = alvo + raizScooby.up * a - raizScooby.forward * a * .12f;
                if (!Verificar(p)) continue;
                seguro = p;
                return true;
            }
            return false;
        }

        private bool Verificar(Vector3 alvo)
        {
            if (!mundoPrivado.IsValid()) return false;
            int n = mundoPrivado.OverlapSphere(alvo, raioLente, sobreposicoes, ~0, QueryTriggerInteraction.Ignore);
            if (n > 0) return false;
            return !protegerScooby || !DentroMalhaDoScooby(alvo);
        }

        private void LateUpdate() { AtualizarProtecao(); }
        private void AtualizarProtecao()
        {
            if (!pronto || !cameraOlhos || !ancoraOlhos || !raizScooby) return;
            if (cameraEspecialAtiva || (detectarCameraEspecial &&
                Vector3.Distance(transform.position, ancoraOlhos.position) > deslocamentoEspecial &&
                (raizScooby.position - ultimaRaiz).sqrMagnitude < .5f))
            {
                emCameraEspecial = true; posicaoValida = true; estado = "CAMERA ESPECIAL (BAU/CINEMATICA)";
                ultimaRaiz = raizScooby.position;
                return;
            }
            emCameraEspecial = false;
            if (Time.unscaledTime >= proximaVarredura)
            {
                Descobrir(); proximaVarredura = Time.unscaledTime + intervaloDescoberta;
            }
            CalcularRaio();
            Sincronizar();
            Vector3 desejado = ancoraOlhos.position;
            Vector3 ajustado;
            if (!Verificar(desejado) && TentarRecuperacaoCurta(desejado, out ajustado))
                desejado = ajustado;
            if ((raizScooby.position - ultimaRaiz).sqrMagnitude > 2.25f)
            {
                Vector3 recuperado;
                posicaoValida = TentarRecuperacaoCurta(desejado, out recuperado);
                if (posicaoValida) ultimoValido = recuperado;
            }
            ultimaRaiz = raizScooby.position;
            if (!posicaoValida)
            {
                Vector3 recuperado;
                if (!TentarRecuperacaoCurta(desejado, out recuperado))
                {
                    estado = "LENTE INSEGURA - BLOQUEADA";
                    return;
                }
                ultimoValido = recuperado;
                posicaoValida = true;
            }
            Vector3 delta = desejado - ultimoValido;
            Vector3 permitido = desejado;
            if (delta.sqrMagnitude > 1e-9f && mundoPrivado.SphereCast(ultimoValido, raioLente, delta.normalized,
                out RaycastHit contato, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                permitido = ultimoValido + delta.normalized * Mathf.Max(0f, contato.distance - folga);
                aproximacoes++;
            }
            if (!Verificar(permitido))
            {
                permitido = ultimoValido;
                aproximacoes++;
            }
            if (!Verificar(permitido))
            {
                posicaoValida = false;
                estado = "SUPERFICIE PENETROU LENTE - BLOQUEADA";
                return;
            }
            ultimoValido = permitido;
            transform.position = permitido;
            estado = (permitido - desejado).sqrMagnitude > 1e-6f ? "LENTE BARRADA PELA SUPERFICIE" : "LENTE EXTERNA";
        }

        private void AoIniciarBuiltin(Camera c)
        {
            if (GraphicsSettings.currentRenderPipeline == null && c == cameraOlhos) AntesDeRenderizar();
        }
        private void AoTerminarBuiltin(Camera c)
        {
            if (GraphicsSettings.currentRenderPipeline == null && c == cameraOlhos) DepoisDeRenderizar();
        }
        private void AoIniciarURP(ScriptableRenderContext ctx, Camera c)
        {
            if (GraphicsSettings.currentRenderPipeline != null && c == cameraOlhos) AntesDeRenderizar();
        }
        private void AoTerminarURP(ScriptableRenderContext ctx, Camera c)
        {
            if (GraphicsSettings.currentRenderPipeline != null && c == cameraOlhos) DepoisDeRenderizar();
        }
        private void AntesDeRenderizar()
        {
            if (cameraOlhos == null || renderEscuro) return;
            // Other gameplay scripts may run in LateUpdate after our component.
            // Re-evaluate in the actual camera callback before culling occurs.
            if (pronto) AtualizarProtecao();
            if (pronto && !emCameraEspecial && !falhaCobertura && posicaoValida) return;
            if (!ocultarVisaoInsegura || emCameraEspecial) return;
            mascaraOriginal = cameraOlhos.cullingMask;
            flagsOriginal = cameraOlhos.clearFlags;
            corOriginal = cameraOlhos.backgroundColor;
            cameraOlhos.cullingMask = 0;
            cameraOlhos.clearFlags = CameraClearFlags.SolidColor;
            cameraOlhos.backgroundColor = new Color(.045f, .05f, .065f, 1f);
            renderEscuro = true;
        }
        private void DepoisDeRenderizar()
        {
            if (!renderEscuro || cameraOlhos == null) return;
            cameraOlhos.cullingMask = mascaraOriginal;
            cameraOlhos.clearFlags = flagsOriginal;
            cameraOlhos.backgroundColor = corOriginal;
            renderEscuro = false;
        }
        private void OnGUI()
        {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

            if (!mostrarDiagnostico || !Application.isPlaying) return;
            SRV273Proxy_81BFB73CF16A33.Label("SRV273Proxy_81BFB73CF16A33_464_0", new Rect(10, Screen.height - 55, 720, 48),
                "[SR53] " + estado + " | malhas: " + ModelosProtegidos +
                " | bloqueios: " + aproximacoes + " | cobertura: " + (falhaCobertura ? "INCOMPLETA" : "OK"));
        }
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= AoIniciarURP;
            RenderPipelineManager.endCameraRendering -= AoTerminarURP;
            Camera.onPreCull -= AoIniciarBuiltin;
            Camera.onPostRender -= AoTerminarBuiltin;
            DepoisDeRenderizar();
            Limpar();
        }
        private void OnDestroy() { Limpar(); }
        private void Limpar()
        {
            pronto = false;
            foreach (Proxy p in proxies)
            {
                if (p.geometriaTras != null) Destroy(p.geometriaTras);
                if (p.bake != null) Destroy(p.bake);
            }
            proxies.Clear(); conhecidos.Clear(); proxyCorpo = null;
            if (cenaPrivada.IsValid() && cenaPrivada.isLoaded)
                SceneManager.UnloadSceneAsync(cenaPrivada);
            cenaPrivada = default(Scene);
        }
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_81BFB73CF16A33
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

