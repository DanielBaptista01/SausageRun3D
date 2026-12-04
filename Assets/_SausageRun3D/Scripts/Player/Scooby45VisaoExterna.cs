using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Correcao 45: renderizacao REALMENTE SEPARADA do corpo 3D e da vista FP.
/// A camera do jogador NAO renderiza a malha inteira do corpo (logo nunca
/// mostra o avesso das orelhas, cabeca ou torso). Um viewmodel pequeno
/// mostra somente as superfícies EXTERNAS de focinho/nariz/patas.
///
/// Nao modifica posicao/rotacao da camera, movimentos, WASD ou fisica.
/// As camadas sao preparadas pelo instalador no Editor.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(32000)]
public sealed class Scooby45VisaoExterna : MonoBehaviour
{
    [Header("Referencias")]
    public Transform scoobyRaiz;
    public Transform modeloCompleto;
    public MonoBehaviour controladorMovimento; // apenas le o estado; nao o altera

    [Header("Camadas de renderizacao (configuradas pela etapa 45)")]
    [HideInInspector] public int camadaCorpo = -1;
    [HideInInspector] public int camadaFocinho = -1;
    [HideInInspector] public Camera[] camerasDoScooby;
    [Tooltip("Malhas com Collider no mesmo GameObject: nao mudam de layer fisica.")]
    [HideInInspector] public Renderer[] malhasComFisicaCompartilhada;

    [Header("Focinho externo da primeira pessoa")]
    public bool criarRepresentacaoDeFocinho = true;
    public Vector3 posicaoFocinho = new Vector3(0f, -0.22f, 0.49f);
    [Range(0.4f, 2f)] public float tamanhoFocinho = 1f;
    [Range(40f, 110f)] public float campoDeVisaoReferencia = 84f;
    public Color corPelagem = new Color(0.49f, 0.255f, 0.155f, 1f);
    public Color corFocinho = new Color(0.53f, 0.285f, 0.185f, 1f);
    public Color corNariz = new Color(0.055f, 0.048f, 0.045f, 1f);

    [Header("Patas dianteiras visiveis ao olhar para baixo")]
    public bool mostrarPatasAoOlharParaBaixo = true;
    public Vector3 posicaoPatas = new Vector3(0f, -0.46f, 0.74f);
    [Range(0.3f, 2f)] public float tamanhoPatas = 1f;
    [Range(5f, 75f)] public float comecarMostrarPatasEmGraus = 24f;
    [Range(20f, 85f)] public float mostrarPatasTotalmenteEmGraus = 52f;

    [Header("Integracao com o jogo")]
    public bool ocultarFocinhoQuandoControleInativo = true;

    [Header("Backup dos ajustes da cena (para desinstalar)")]
    [HideInInspector] public GameObject[] objetosOriginais;
    [HideInInspector] public int[] camadasOriginais;
    [HideInInspector] public Camera[] camerasAnteriores;
    [HideInInspector] public int[] mascarasAnteriores;
    [HideInInspector] public MonoBehaviour[] componentesAntigos;
    [HideInInspector] public bool[] estadosAntigos;

    [Header("Diagnostico")]
    public bool mostrarDiagnostico = false;

    private Camera cameraAlvo;
    private GameObject raizViewmodel;
    private Transform grupoFocinho;
    private Transform grupoPatas;
    private Mesh malhaEsfera;
    private Mesh malhaFocinho;
    private Material materialPelagem;
    private Material materialFocinho;
    private Material materialNariz;
    private bool mostrouErro;
    private readonly Dictionary<Renderer, bool> estadosDeRenderizacao = new Dictionary<Renderer, bool>();

    private void Awake()
    {
        cameraAlvo = GetComponent<Camera>();
        if (scoobyRaiz == null)
        {
            Transform t = transform;
            while (t != null)
            {
                if (string.Equals(t.name, "Scooby", StringComparison.OrdinalIgnoreCase))
                { scoobyRaiz = t; break; }
                t = t.parent;
            }
        }
        if (Application.isPlaying) CriarVistaExterna();
    }

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            RenderPipelineManager.beginCameraRendering += AoComecarRenderCamera;
            RenderPipelineManager.endCameraRendering += AoTerminarRenderCamera;
        }
        if (cameraAlvo == null) cameraAlvo = GetComponent<Camera>();
        if (Application.isPlaying && raizViewmodel == null) CriarVistaExterna();
        ManterMascaraSegura();
    }

    private void LateUpdate()
    {
        // Apenas mascara de renderizacao. Nao toca na transform da camera.
        ManterMascaraSegura();
        if (!Application.isPlaying || raizViewmodel == null) return;

        // Mantem focinho e patas numa posicao visual equivalente se o FOV da
        // camera mudar (zoom / ponto focal). Nao modifica o campo de visao.
        float fov = cameraAlvo != null ? cameraAlvo.fieldOfView : campoDeVisaoReferencia;
        float refTan = Mathf.Tan(Mathf.Clamp(campoDeVisaoReferencia, 40f, 110f) * .5f * Mathf.Deg2Rad);
        float fator = Mathf.Tan(Mathf.Clamp(fov, 15f, 160f) * .5f * Mathf.Deg2Rad) / Mathf.Max(.001f, refTan);
        raizViewmodel.transform.localScale = new Vector3(fator, fator, 1f);

        bool controleAtivo = !ocultarFocinhoQuandoControleInativo ||
                            controladorMovimento == null || controladorMovimento.isActiveAndEnabled;
        if (grupoFocinho != null && grupoFocinho.gameObject.activeSelf != controleAtivo)
            grupoFocinho.gameObject.SetActive(controleAtivo);
        if (grupoPatas == null) return;

        if (!controleAtivo || !mostrarPatasAoOlharParaBaixo)
        {
            grupoPatas.gameObject.SetActive(false);
            return;
        }

        // Angulo em relacao ao corpo; nao muda com yaw (WASD preservado).
        Vector3 frenteLocal = scoobyRaiz != null
            ? scoobyRaiz.InverseTransformDirection(transform.forward).normalized
            : transform.forward;
        float anguloBaixo = Mathf.Asin(Mathf.Clamp(-frenteLocal.y, -1f, 1f)) * Mathf.Rad2Deg;
        float intervalo = Mathf.Max(1f, mostrarPatasTotalmenteEmGraus - comecarMostrarPatasEmGraus);
        float t = Mathf.Clamp01((anguloBaixo - comecarMostrarPatasEmGraus) / intervalo);
        t = t * t * (3f - 2f * t);
        bool visivel = t > 0.008f;
        if (grupoPatas.gameObject.activeSelf != visivel) grupoPatas.gameObject.SetActive(visivel);
        if (visivel)
        {
            // Escala gradual em vez de material transparente: nao ha superficies internas.
            grupoPatas.localScale = Vector3.one * tamanhoPatas * Mathf.Max(0.01f, t);
        }
    }

    private bool CameraEhDoScooby(Camera cam)
    {
        if (cam == null) return false;
        if (camerasDoScooby != null)
            foreach (Camera c in camerasDoScooby) if (cam == c) return true;
        return cam == cameraAlvo;
    }

    private void AoComecarRenderCamera(ScriptableRenderContext context, Camera cam)
    {
        if (!Application.isPlaying || !CameraEhDoScooby(cam) ||
            malhasComFisicaCompartilhada == null) return;
        foreach (Renderer r in malhasComFisicaCompartilhada)
        {
            if (r == null) continue;
            if (!estadosDeRenderizacao.ContainsKey(r))
                estadosDeRenderizacao[r] = r.forceRenderingOff;
            r.forceRenderingOff = true;
        }
    }

    private void AoTerminarRenderCamera(ScriptableRenderContext context, Camera cam)
    {
        if (CameraEhDoScooby(cam)) RestaurarRenderizacaoTemporaria();
    }

    private void RestaurarRenderizacaoTemporaria()
    {
        foreach (KeyValuePair<Renderer, bool> p in estadosDeRenderizacao)
            if (p.Key != null) p.Key.forceRenderingOff = p.Value;
        estadosDeRenderizacao.Clear();
    }

    private void ManterMascaraSegura()
    {
        if (camadaCorpo < 0 || camadaCorpo > 31 || camadaFocinho < 0 || camadaFocinho > 31)
            return;

        int corpoBit = 1 << camadaCorpo;
        int vistaBit = 1 << camadaFocinho;
        if (camerasDoScooby == null || camerasDoScooby.Length == 0)
        {
            if (cameraAlvo != null)
                cameraAlvo.cullingMask = (cameraAlvo.cullingMask & ~corpoBit) | vistaBit;
            return;
        }
        foreach (Camera cam in camerasDoScooby)
        {
            if (cam == null) continue;
            int mascara = cam.cullingMask & ~corpoBit & ~vistaBit;
            if (cam == cameraAlvo) mascara |= vistaBit;
            if (cam.cullingMask != mascara) cam.cullingMask = mascara;
        }
    }

    private void CriarVistaExterna()
    {
        if (!Application.isPlaying || raizViewmodel != null || !criarRepresentacaoDeFocinho) return;
        if (camadaFocinho < 0 || camadaFocinho > 31)
        {
            if (!mostrouErro)
            {
                mostrouErro = true;
                Debug.LogWarning("[Scooby 45] Camada do viewmodel nao configurada. Execute o instalador 45.", this);
            }
            return;
        }
        raizViewmodel = new GameObject("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
        raizViewmodel.layer = camadaFocinho;
        raizViewmodel.transform.SetParent(transform, false);
        raizViewmodel.transform.localPosition = Vector3.zero;
        raizViewmodel.transform.localRotation = Quaternion.identity;
        raizViewmodel.transform.localScale = Vector3.one;

        malhaEsfera = CriarEsfera(12, 18);
        malhaFocinho = CriarMalhaFocinho(16);
        materialPelagem = NovoMaterial("45_Pelagem_Externa", corPelagem);
        materialFocinho = NovoMaterial("45_Focinho_Externo", corFocinho);
        materialNariz = NovoMaterial("45_Nariz_Externo", corNariz);

        grupoFocinho = NovoGrupo("Focinho_e_Nariz_Externos", raizViewmodel.transform);
        grupoFocinho.localPosition = posicaoFocinho;
        grupoFocinho.localScale = Vector3.one * tamanhoFocinho;
        CriarParte("Focinho_anatomico_externo", grupoFocinho, malhaFocinho, materialFocinho,
            Vector3.zero, Vector3.one, Quaternion.identity);
        CriarParte("Nariz_preto", grupoFocinho, malhaEsfera, materialNariz,
            new Vector3(0f, 0.006f, 0.265f), new Vector3(.135f, .078f, .092f), Quaternion.identity);
        CriarParte("Nariz_reflexo_discreto", grupoFocinho, malhaEsfera, materialFocinho,
            new Vector3(-.035f, .051f, .331f), new Vector3(.021f, .009f, .012f), Quaternion.identity);

        grupoPatas = NovoGrupo("Patas_Dianteiras_Externas", raizViewmodel.transform);
        grupoPatas.localPosition = posicaoPatas;
        for (int i = 0; i < 2; i++)
        {
            float direcao = i == 0 ? -1f : 1f;
            Transform pata = NovoGrupo(i == 0 ? "Pata_Dianteira_Esquerda" : "Pata_Dianteira_Direita", grupoPatas);
            pata.localPosition = new Vector3(direcao * .205f, 0f, 0f);
            CriarParte("Pata_externa", pata, malhaEsfera, materialPelagem,
                new Vector3(0f, 0f, 0f), new Vector3(.13f, .083f, .18f), Quaternion.identity);
            for (int dedo = -1; dedo <= 1; dedo++)
            {
                CriarParte("Dedo_" + (dedo + 1), pata, malhaEsfera, materialPelagem,
                    new Vector3(dedo * .057f, -.018f, .108f),
                    new Vector3(.046f, .043f, .065f), Quaternion.identity);
                CriarParte("Unha_" + (dedo + 1), pata, malhaEsfera, materialNariz,
                    new Vector3(dedo * .057f, -.016f, .162f),
                    new Vector3(.015f, .012f, .022f), Quaternion.identity);
            }
        }
        grupoPatas.gameObject.SetActive(false);
    }

    private Transform NovoGrupo(string nome, Transform pai)
    {
        GameObject go = new GameObject(nome);
        go.layer = camadaFocinho;
        go.transform.SetParent(pai, false);
        return go.transform;
    }

    private GameObject CriarParte(string nome, Transform pai, Mesh malha, Material material,
        Vector3 posicao, Vector3 escala, Quaternion rotacao)
    {
        GameObject go = new GameObject(nome);
        go.layer = camadaFocinho;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = posicao;
        go.transform.localRotation = rotacao;
        go.transform.localScale = escala;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = malha;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        // Sem Collider e sem Rigidbody: nao altera a fisica nem a coleta do jogo.
        return go;
    }

    private static Material NovoMaterial(string nome, Color cor)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Unlit/Color");
        Material m = new Material(s) { name = nome };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .24f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    private static Mesh CriarEsfera(int anelas, int segmentos)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int y = 0; y <= anelas; y++)
        {
            float v = (float)y / anelas;
            float theta = v * Mathf.PI;
            for (int x = 0; x <= segmentos; x++)
            {
                float u = (float)x / segmentos;
                float phi = u * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi),
                    Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                verts.Add(n); normals.Add(n); uvs.Add(new Vector2(u, v));
            }
        }
        for (int y = 0; y < anelas; y++)
            for (int x = 0; x < segmentos; x++)
            {
                int a = y * (segmentos + 1) + x;
                int b = a + segmentos + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        Mesh m = new Mesh { name = "Scooby45_EsferaExterna" };
        m.SetVertices(verts); m.SetNormals(normals); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh CriarMalhaFocinho(int segmentos)
    {
        // Superficie FECHADA e com faces voltadas para fora; nenhuma face interna.
        float[] prof = { -.14f, -.065f, .035f, .13f, .205f, .275f };
        float[] rx = { .12f, .20f, .18f, .146f, .105f, .073f };
        float[] ry = { .064f, .114f, .107f, .092f, .072f, .049f };
        float[] altura = { -.075f, -.052f, -.033f, -.013f, -.005f, -.01f };
        var vs = new List<Vector3>();
        var uv = new List<Vector2>();
        var inds = new List<int>();
        for (int r = 0; r < prof.Length; r++)
        {
            for (int s = 0; s <= segmentos; s++)
            {
                float ang = 2f * Mathf.PI * s / segmentos;
                vs.Add(new Vector3(Mathf.Cos(ang) * rx[r],
                    altura[r] + Mathf.Sin(ang) * ry[r], prof[r]));
                uv.Add(new Vector2((float)s / segmentos, (float)r / (prof.Length - 1)));
            }
        }
        for (int r = 0; r < prof.Length - 1; r++)
        {
            for (int s = 0; s < segmentos; s++)
            {
                int a = r * (segmentos + 1) + s;
                int b = a + segmentos + 1;
                // Winding externo para eixo longitudinal +Z.
                inds.Add(a); inds.Add(a + 1); inds.Add(b);
                inds.Add(a + 1); inds.Add(b + 1); inds.Add(b);
            }
        }
        int tampaInicio = vs.Count;
        vs.Add(new Vector3(0f, altura[0], prof[0])); uv.Add(new Vector2(.5f, .5f));
        int tampaFim = vs.Count;
        int fim = prof.Length - 1;
        vs.Add(new Vector3(0f, altura[fim], prof[fim])); uv.Add(new Vector2(.5f, .5f));
        for (int s = 0; s < segmentos; s++)
        {
            inds.Add(tampaInicio); inds.Add(s + 1); inds.Add(s);
            int b = fim * (segmentos + 1) + s;
            inds.Add(tampaFim); inds.Add(b); inds.Add(b + 1);
        }
        Mesh m = new Mesh { name = "Scooby45_FocinhoExterno" };
        m.SetVertices(vs); m.SetUVs(0, uv); m.SetTriangles(inds, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AoComecarRenderCamera;
        RenderPipelineManager.endCameraRendering -= AoTerminarRenderCamera;
        RestaurarRenderizacaoTemporaria();
        LimparRuntime();
    }
    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= AoComecarRenderCamera;
        RenderPipelineManager.endCameraRendering -= AoTerminarRenderCamera;
        RestaurarRenderizacaoTemporaria();
        LimparRuntime();
    }

    private void LimparRuntime()
    {
        if (!Application.isPlaying) return;
        if (raizViewmodel != null) Destroy(raizViewmodel);
        raizViewmodel = null;
        if (materialPelagem != null) Destroy(materialPelagem);
        if (materialFocinho != null) Destroy(materialFocinho);
        if (materialNariz != null) Destroy(materialNariz);
        if (malhaEsfera != null) Destroy(malhaEsfera);
        if (malhaFocinho != null) Destroy(malhaFocinho);
        materialPelagem = materialFocinho = materialNariz = null;
        malhaEsfera = malhaFocinho = null;
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarDiagnostico || cameraAlvo == null || !Application.isPlaying) return;
        SRV273Proxy_4CA687412A49B0.Box("SRV273Proxy_4CA687412A49B0_411_0", new Rect(12f, Screen.height - 60f, 640f, 35f),
            "Scooby 45: original oculto na FP | focinho externo " +
            (raizViewmodel != null ? "ativo" : "INATIVO") +
            " | Camera: " + cameraAlvo.name);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_4CA687412A49B0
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

