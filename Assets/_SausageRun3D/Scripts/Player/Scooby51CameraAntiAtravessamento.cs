using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 51 - Anticlipping VISUAL da camera: nunca move o Scooby, o CharacterController,
/// a rotacao da camera nem os controles. Antes da renderizacao, impede que a
/// LENTE atravesse superficies entre o centro do jogador e a posicao desejada.
/// Depois da renderizacao, devolve a posicao escrita pelos scripts de gameplay.
/// 
/// Colliders existentes: PhysicsScene do jogo.
/// Objetos estaticos SEM collider: MeshColliders COPIADOS para uma cena de fisica
/// INDEPENDENTE (sem renderers ou fisica compartilhada com a fase).
/// 
/// LIMITACAO: malhas animadas, com buracos/normais invertidas, ou camera ja
/// inserida em geometria sem origem segura exigem reparo da cena/FBX. Este
/// componente NAO corta o modelo do Scooby, nem cria partes artificiais.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(32150)]
public sealed class Scooby51CameraAntiAtravessamento : MonoBehaviour
{
    [Header("REFERENCIAS")]
    public Transform raizScooby;
    [Tooltip("Se este componente estiver desabilitado (ex.: escondido no bau), a protecao nao desloca a camera.")]
    public MonoBehaviour controladorMovimento;

    [Header("PROTECAO DE SUPERFICIES")]
    public LayerMask camadasSolidas = ~0;
    [Range(0.035f, 0.22f)] public float raioMinimoDaLente = 0.055f;
    [Range(0.005f, 0.075f)] public float folgaDaSuperficie = 0.018f;
    [Range(0.4f, 2f)] public float distanciaMaximaDoCorpo = 1.35f;
    [Tooltip("Cria APENAS em Play Mode, em outra PhysicsScene, colisoes para objetos estaticos sem Collider.")]
    public bool protegerGeometriaSemCollider = true;
    [Range(30, 1800)] public int limiteMalhasEstaticas = 800;

    [Header("DIAGNOSTICO")]
    public bool diagnosticoNoConsole = true;
    public bool desenharReferencia;
    [SerializeField] private int malhasProtegidasSemCollider;
    [SerializeField] private int malhasIgnoradas;
    [SerializeField] private string ultimoEstado = "Aguardando Play Mode";

    private Camera cameraAlvo;
    private PhysicsScene fisicaDaFase;
    private Scene cenaConsulta;
    private PhysicsScene fisicaConsulta;
    private bool possuiCenaConsulta;
    private bool iniciouConsulta;
    private bool duranteRender;
    private Vector3 posicaoAntesDoRender;
    private Vector3 ultimoInicioSeguro;
    private bool possuiInicioSeguro;
    private readonly RaycastHit[] hitsDaFase = new RaycastHit[160];
    private readonly RaycastHit[] hitsDaConsulta = new RaycastHit[160];
    private readonly Collider[] overlaps = new Collider[160];
    private int mensagens;

    private void Awake()
    {
        cameraAlvo = GetComponent<Camera>();
        if (raizScooby == null)
        {
            Transform cursor = transform;
            while (cursor != null && cursor.name != "Scooby") cursor = cursor.parent;
            raizScooby = cursor;
        }
        if (raizScooby != null) fisicaDaFase = raizScooby.gameObject.scene.GetPhysicsScene();
    }

    private void Start()
    {
        if (Application.isPlaying && protegerGeometriaSemCollider) MontarConsultaGeometrica();
        if (raizScooby == null && diagnosticoNoConsole)
            Debug.LogError("[Scooby 51] A raiz Scooby nao foi atribuida. Camera NAO sera movida.", this);
    }

    private void OnEnable()
    {
        cameraAlvo = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += InicioSRP;
        RenderPipelineManager.endCameraRendering += FimSRP;
        Camera.onPreCull += InicioBuiltin;
        Camera.onPostRender += FimBuiltin;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= InicioSRP;
        RenderPipelineManager.endCameraRendering -= FimSRP;
        Camera.onPreCull -= InicioBuiltin;
        Camera.onPostRender -= FimBuiltin;
        ReporCamera();
        EncerrarConsultaGeometrica();
    }

    private void OnDestroy() { ReporCamera(); EncerrarConsultaGeometrica(); }

    private void InicioSRP(ScriptableRenderContext contexto, Camera c)
    {
        if (GraphicsSettings.currentRenderPipeline != null && c == cameraAlvo) ProtegerAntesDeRenderizar();
    }
    private void FimSRP(ScriptableRenderContext contexto, Camera c)
    {
        if (GraphicsSettings.currentRenderPipeline != null && c == cameraAlvo) ReporCamera();
    }
    private void InicioBuiltin(Camera c)
    {
        if (GraphicsSettings.currentRenderPipeline == null && c == cameraAlvo) ProtegerAntesDeRenderizar();
    }
    private void FimBuiltin(Camera c)
    {
        if (GraphicsSettings.currentRenderPipeline == null && c == cameraAlvo) ReporCamera();
    }

    private bool EhDoScooby(Collider collider)
    {
        return collider == null || (raizScooby != null && collider.transform.IsChildOf(raizScooby));
    }

    private bool TemObstaculo(Vector3 ponto, float raio)
    {
        if (fisicaDaFase.IsValid())
        {
            int quantidade = fisicaDaFase.OverlapSphere(ponto, raio, overlaps, camadasSolidas.value, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < quantidade; i++)
                if (overlaps[i] != null && !EhDoScooby(overlaps[i])) return true;
        }
        if (possuiCenaConsulta && fisicaConsulta.IsValid())
        {
            int quantidade = fisicaConsulta.OverlapSphere(ponto, raio, overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (quantidade > 0) return true;
        }
        return false;
    }

    private float PrimeiraSuperficie(Vector3 origem, Vector3 direcao, float distancia, float raio)
    {
        float livre = distancia;
        if (fisicaDaFase.IsValid())
        {
            int quantidade = fisicaDaFase.SphereCast(origem, raio, direcao, hitsDaFase, distancia, camadasSolidas.value, QueryTriggerInteraction.Ignore);
            if (quantidade >= hitsDaFase.Length && diagnosticoNoConsole && mensagens++ < 3)
                Debug.LogWarning("[Scooby 51] Muitos Colliders no SphereCast. Revise camadasSolidas.", this);
            for (int i = 0; i < quantidade; i++)
                if (!EhDoScooby(hitsDaFase[i].collider)) livre = Mathf.Min(livre, hitsDaFase[i].distance);
        }
        if (possuiCenaConsulta && fisicaConsulta.IsValid())
        {
            int quantidade = fisicaConsulta.SphereCast(origem, raio, direcao, hitsDaConsulta, distancia, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < quantidade; i++)
                if (hitsDaConsulta[i].collider != null) livre = Mathf.Min(livre, hitsDaConsulta[i].distance);
        }
        return livre;
    }

    private float CalcularRaio()
    {
        // Engloba a diagonal do plano Near, nao so o ponto central da lente.
        float near = Mathf.Max(.005f, cameraAlvo.nearClipPlane);
        float meioAlto = near * Mathf.Tan(Mathf.Deg2Rad * cameraAlvo.fieldOfView * .5f);
        float meioLargo = meioAlto * Mathf.Max(.1f, cameraAlvo.aspect);
        return Mathf.Clamp(Mathf.Max(raioMinimoDaLente, Mathf.Sqrt(meioAlto * meioAlto + meioLargo * meioLargo) + folgaDaSuperficie), .035f, .28f);
    }

    private bool EscolherOrigem(Vector3 destino, float raio, out Vector3 origem)
    {
        Vector3 local = raizScooby.InverseTransformPoint(destino);
        float altura = Mathf.Clamp(local.y, .25f, 1.2f);
        float[] recuos = { 0f, .10f, .22f, .36f, .5f };
        for (int i = 0; i < recuos.Length; i++)
        {
            Vector3 p = raizScooby.TransformPoint(new Vector3(0f, altura, -recuos[i]));
            if (Vector3.Distance(p, destino) > distanciaMaximaDoCorpo) continue;
            if (!TemObstaculo(p, raio))
            {
                origem = p;
                ultimoInicioSeguro = p;
                possuiInicioSeguro = true;
                return true;
            }
        }
        if (possuiInicioSeguro && (ultimoInicioSeguro - destino).sqrMagnitude < .8f * .8f &&
            !TemObstaculo(ultimoInicioSeguro, raio))
        { origem = ultimoInicioSeguro; return true; }
        origem = destino;
        return false;
    }

    private void ProtegerAntesDeRenderizar()
    {
        if (!Application.isPlaying || duranteRender || cameraAlvo == null || raizScooby == null) return;
        if (controladorMovimento != null && !controladorMovimento.isActiveAndEnabled) return;
        if (!fisicaDaFase.IsValid()) fisicaDaFase = raizScooby.gameObject.scene.GetPhysicsScene();

        Vector3 desejada = transform.position;
        float raio = CalcularRaio();
        if (!EscolherOrigem(desejada, raio, out Vector3 origem))
        {
            ultimoEstado = "SEM ORIGEM SEGURA: camera dentro/colada ao obstaculo; verificar colliders e spawn";
            if (diagnosticoNoConsole && mensagens++ < 5)
                Debug.LogWarning("[Scooby 51] " + ultimoEstado + ". Nenhuma posicao arbitraria aplicada.", this);
            return;
        }

        Vector3 delta = desejada - origem;
        float distancia = delta.magnitude;
        if (distancia < 0.0001f)
        {
            if (TemObstaculo(desejada, raio)) CorrigirPosicao(origem, desejada, "lente sobreposta");
            else ultimoEstado = "Lente externa: sem correcao";
            return;
        }
        if (distancia > distanciaMaximaDoCorpo)
        {
            ultimoEstado = "Modo especial: camera distante do Scooby; nao interferir (bau/cutscene)";
            return;
        }

        Vector3 direcao = delta / distancia;
        float livre = PrimeiraSuperficie(origem, direcao, distancia, raio);
        Vector3 posicaoSegura = livre < distancia - 0.0001f
            ? origem + direcao * Mathf.Clamp(livre - folgaDaSuperficie, 0f, distancia)
            : desejada;
        if (TemObstaculo(posicaoSegura, raio)) posicaoSegura = origem;
        if ((posicaoSegura - desejada).sqrMagnitude > .0000005f)
            CorrigirPosicao(posicaoSegura, desejada, "camera limitada pelo exterior da superficie");
        else ultimoEstado = "Lente livre; geometria normal";
    }

    private void CorrigirPosicao(Vector3 segura, Vector3 original, string estado)
    {
        posicaoAntesDoRender = original;
        transform.position = segura; // somente para ESTE render, nao altera input/WASD
        duranteRender = true;
        ultimoEstado = estado + " (" + Vector3.Distance(original, segura).ToString("F3") + "m)";
    }

    private void ReporCamera()
    {
        if (!duranteRender) return;
        transform.position = posicaoAntesDoRender;
        duranteRender = false;
    }

    private void MontarConsultaGeometrica()
    {
        if (iniciouConsulta || raizScooby == null) return;
        iniciouConsulta = true;
        try
        {
            // A scene com fisica PRIVADA impede que proxies modifiquem colisao,
            // rigidbodies, triggers, NavMesh ou WASD da fase.
            cenaConsulta = SceneManager.CreateScene("__Scooby51_Superficies_ApenasCamera_" + this.GetScoobyRuntimeKey66(),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            fisicaConsulta = cenaConsulta.GetPhysicsScene();
            possuiCenaConsulta = fisicaConsulta.IsValid();
            if (!possuiCenaConsulta) return;

            MeshFilter[] filtros = FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            foreach (MeshFilter mf in filtros)
            {
                if (malhasProtegidasSemCollider >= limiteMalhasEstaticas) break;
                if (mf == null || !mf.gameObject.activeInHierarchy || mf.transform.IsChildOf(raizScooby)) continue;
                if (mf.gameObject.scene != raizScooby.gameObject.scene) continue;
                if (mf.GetComponentInParent<Rigidbody>() != null || mf.GetComponentInParent<Collider>() != null) continue;
                Renderer rend = mf.GetComponent<Renderer>();
                Mesh mesh = mf.sharedMesh;
                if (rend == null || !rend.enabled || mesh == null || mesh.vertexCount < 3) continue;
                if (rend is ParticleSystemRenderer) continue;
                if (!mesh.isReadable) { malhasIgnoradas++; continue; }
                try
                {
                    GameObject proxy = new GameObject("__CAMERA51_" + mf.name);
                    SceneManager.MoveGameObjectToScene(proxy, cenaConsulta);
                    proxy.hideFlags = HideFlags.HideAndDontSave;
                    proxy.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    proxy.transform.localScale = mf.transform.lossyScale;
                    MeshCollider collider = proxy.AddComponent<MeshCollider>();
                    collider.convex = false;
                    collider.sharedMesh = mesh;
                    malhasProtegidasSemCollider++;
                }
                catch (Exception ex)
                {
                    malhasIgnoradas++;
                    if (diagnosticoNoConsole && mensagens++ < 4)
                        Debug.LogWarning("[Scooby 51] Proxy indisponivel: " + mf.name + ": " + ex.Message, this);
                }
            }
            if (diagnosticoNoConsole)
                Debug.Log("[Scooby 51] Consulta geometrica ISOLADA criada. Proxies=" + malhasProtegidasSemCollider +
                    ", pulados=" + malhasIgnoradas + ". Nenhum Collider foi adicionado a fase.", this);
        }
        catch (Exception ex)
        {
            possuiCenaConsulta = false;
            if (diagnosticoNoConsole)
                Debug.LogWarning("[Scooby 51] Fallback: somente Colliders reais. " + ex.Message, this);
        }
    }

    private void EncerrarConsultaGeometrica()
    {
        if (Application.isPlaying && cenaConsulta.IsValid() && cenaConsulta.isLoaded)
            SceneManager.UnloadSceneAsync(cenaConsulta);
        possuiCenaConsulta = false;
        iniciouConsulta = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (!desenharReferencia || raizScooby == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, .065f);
        Gizmos.DrawLine(raizScooby.position + Vector3.up * .4f, transform.position);
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!Application.isPlaying || !desenharReferencia) return;
        SRV273Proxy_7B897807547D84.Box("SRV273Proxy_7B897807547D84_327_0", new Rect(12, Screen.height - 55, Mathf.Min(650f, Screen.width - 24f), 42),
            "Scooby51 | " + ultimoEstado + "\nProxies estaticos: " + malhasProtegidasSemCollider +
            " | sem proxy: " + malhasIgnoradas);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_7B897807547D84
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

