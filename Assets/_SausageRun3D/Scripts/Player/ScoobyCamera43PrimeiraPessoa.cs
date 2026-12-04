using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Correcao 43: protege a posicao da camera FP contra scripts legados que a
/// recolocam dentro da cabeca. Nao altera rotacao, velocidade ou WASD.
/// Ocultacao de orelhas separadas ocorre SOMENTE na renderizacao desta camera.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(32000)]
public sealed class ScoobyCamera43PrimeiraPessoa : MonoBehaviour
{
    [Header("Referencias - detectadas no instalador")]
    public Transform scoobyRaiz;
    public Transform scoobyVisual;
    public MonoBehaviour controladorMovimento;

    [Header("Posicao do ponto de vista - coordenadas LOCAIS do Scooby")]
    public Vector3 olhosNaRaiz = new Vector3(0f, 0.51f, 0.80f);
    public bool fixarPosicaoNoFinalDoFrame = true;

    [Header("Preservar agachar e oscilacao de passos")]
    public bool preservarOscilacaoEAgachamento = true;
    [Range(0f, 0.3f)] public float limiteAgacharY = 0.17f;
    [Range(0f, 0.1f)] public float limitePassosXZ = 0.045f;

    [Header("Orelhas como malhas separadas (opcional)")]
    public bool ocultarOrelhasApenasNestaCamera = true;
    [Tooltip("Nao inclui o modelo inteiro, apenas Renderers cujo nome indica orelha.")]
    public Renderer[] renderizadoresOrelhas;

    [Header("Restauracao - preenchido pelo instalador") ]
    [HideInInspector] public bool instalacaoRegistrada;
    [HideInInspector] public Vector3 posicaoAnteriorRaiz;
    [HideInInspector] public float fovAnterior;
    [HideInInspector] public float nearAnterior;
    [HideInInspector] public Camera[] camerasConhecidas;
    [HideInInspector] public bool[] estadosOriginais;
    [HideInInspector] public AudioListener[] audioConhecidos;
    [HideInInspector] public bool[] estadosAudioOriginais;
    [HideInInspector] public Camera referenciaCameraControladorAnterior;
    [HideInInspector] public bool referenciaControladorRegistrada;
    [HideInInspector] public MonoBehaviour eyeSettingsAntigo;
    [HideInInspector] public bool eyeSettingsEraAtivo;

    [Header("Diagnostico (opcional)")]
    public bool mostrarDiagnosticoNoGame = false;

    private Camera minhaCamera;
    private Vector3 referenciaOriginal;
    private Vector3 ultimaPosicaoAplicada;
    private bool iniciou;
    private readonly Dictionary<Renderer, bool> forcaOriginal = new Dictionary<Renderer, bool>();

    private void Awake()
    {
        minhaCamera = GetComponent<Camera>();
        if (scoobyRaiz == null) scoobyRaiz = transform.root;
        referenciaOriginal = scoobyRaiz.InverseTransformPoint(transform.position);
        ultimaPosicaoAplicada = referenciaOriginal;
        iniciou = true;
        ProcurarOrelhasSeparadas();
        Debug.Log("[Scooby 43] Controle de posicao FP ativo em " + name + ". Raiz=" +
            scoobyRaiz.name + ", ancora=" + olhosNaRaiz.ToString("F3") + ". WASD preservado.", this);
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += AoComecarRenderizacao;
        RenderPipelineManager.endCameraRendering += AoTerminarRenderizacao;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AoComecarRenderizacao;
        RenderPipelineManager.endCameraRendering -= AoTerminarRenderizacao;
        RestaurarOrelhas();
    }

    private void LateUpdate()
    {
        if (!iniciou || !fixarPosicaoNoFinalDoFrame || scoobyRaiz == null) return;
        // Nao interferir em camera especial durante escondido/capturado.
        if (controladorMovimento != null && !controladorMovimento.isActiveAndEnabled) return;

        Vector3 deslocamento = Vector3.zero;
        if (preservarOscilacaoEAgachamento)
        {
            Vector3 atual = scoobyRaiz.InverseTransformPoint(transform.position);
            // Nao interpretar o proprio ultimo deslocamento como um segundo passo.
            if ((atual - ultimaPosicaoAplicada).sqrMagnitude > 0.000004f)
            {
                Vector3 diferenca = atual - referenciaOriginal;
                deslocamento.x = Mathf.Clamp(diferenca.x, -limitePassosXZ, limitePassosXZ);
                deslocamento.y = Mathf.Clamp(diferenca.y, -limiteAgacharY, 0.055f);
                deslocamento.z = Mathf.Clamp(diferenca.z, -limitePassosXZ, limitePassosXZ);
            }
        }

        Vector3 posicaoLocal = olhosNaRaiz + deslocamento;
        transform.position = scoobyRaiz.TransformPoint(posicaoLocal);
        ultimaPosicaoAplicada = posicaoLocal;
        // IMPORTANTE: NAO alterar transform.rotation/localRotation aqui.
    }

    private void ProcurarOrelhasSeparadas()
    {
        if (scoobyVisual == null || renderizadoresOrelhas != null && renderizadoresOrelhas.Length > 0) return;
        List<Renderer> encontrados = new List<Renderer>();
        Renderer[] rens = scoobyVisual.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in rens)
        {
            if (r == null) continue;
            string nome = (r.name + " " + r.gameObject.name).ToLowerInvariant();
            if (nome.Contains("orelha") || nome.Contains("ear_left") ||
                nome.Contains("ear_right") || nome.Contains("left_ear") || nome.Contains("right_ear"))
                encontrados.Add(r);
        }
        renderizadoresOrelhas = encontrados.ToArray();
    }

    private void AoComecarRenderizacao(ScriptableRenderContext contexto, Camera camera)
    {
        if (camera != minhaCamera || !ocultarOrelhasApenasNestaCamera || renderizadoresOrelhas == null) return;
        forcaOriginal.Clear();
        foreach (Renderer r in renderizadoresOrelhas)
        {
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            forcaOriginal[r] = r.forceRenderingOff;
            r.forceRenderingOff = true;
        }
    }

    private void AoTerminarRenderizacao(ScriptableRenderContext contexto, Camera camera)
    {
        if (camera == minhaCamera) RestaurarOrelhas();
    }

    private void RestaurarOrelhas()
    {
        foreach (KeyValuePair<Renderer, bool> par in forcaOriginal)
            if (par.Key != null) par.Key.forceRenderingOff = par.Value;
        forcaOriginal.Clear();
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarDiagnosticoNoGame || minhaCamera == null || scoobyRaiz == null) return;
        string msg = "CAMERA 43: " + minhaCamera.name +
            " | ativa: " + (minhaCamera.enabled ? "sim" : "nao") +
            " | posicao local: " + scoobyRaiz.InverseTransformPoint(transform.position).ToString("F2") +
            " | ancora: " + olhosNaRaiz.ToString("F2");
        SRV273Proxy_31BC7317831B16.Box("SRV273Proxy_31BC7317831B16_157_0", new Rect(10f, Screen.height - 40f, Mathf.Min(Screen.width - 20f, 750f), 30f), msg);
    }

    private void OnDrawGizmosSelected()
    {
        if (scoobyRaiz == null) return;
        Vector3 ponto = scoobyRaiz.TransformPoint(olhosNaRaiz);
        Gizmos.color = new Color(0f, 0.9f, 0.65f, 0.9f);
        Gizmos.DrawWireSphere(ponto, .025f);
        Gizmos.DrawRay(ponto, transform.forward * .3f);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_31BC7317831B16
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

