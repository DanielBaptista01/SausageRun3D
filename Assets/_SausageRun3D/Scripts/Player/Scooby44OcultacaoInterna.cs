using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Correcao 44: esconde fragmentos do modelo que cercam a camera FP, sem mover a
/// camera ou o Scooby. Materiais sao copiados SOMENTE em Play Mode. Os originais
/// sao restaurados ao desabilitar este componente.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class Scooby44OcultacaoInterna : MonoBehaviour
{
    [Header("Referencias")]
    public Transform scoobyRaiz;
    public Transform scoobyVisual;

    [Header("Volume invisivel ao redor dos olhos (LOCAL do Scooby)")]
    [Tooltip("Posicao central segue a CAMERA em X/Y/Z locais do Scooby, mas NAO gira junto com o mouse.")]
    public Vector3 deslocamentoCentro = new Vector3(0f, 0.025f, -0.035f);
    [Tooltip("Metades do volume: X largura, Y altura, Z profundidade. Aumente X se orelhas ainda aparecerem.")]
    public Vector3 meiaExtensao = new Vector3(0.72f, 0.31f, 0.40f);
    [Tooltip("Pequeno raio extra exatamente junto da lente; mantenha baixo para preservar focinho.")]
    [Range(0f, 0.28f)] public float raioProximoDaLente = 0.12f;

    [Header("Reparo visual")]
    [Tooltip("Se marcado, aplica recorte aos Renderers do modelo. Malhas de olhos, nariz, focinho e patas SEPARADAS ficam intactas.")]
    public bool preservarMalhasDistantes = true;
    [Tooltip("Permite que um material importe cores armazenadas nos vertices do FBX.")]
    public bool usarCoresDosVertices = false;
    [Tooltip("Nao utiliza transparencia gradual. Superficies sao totalmente presentes ou ausentes, sem fantasmas.")]
    public float alphaCutoff = 0.05f;

    [Header("Restauracao dos scripts antigos") ]
    [HideInInspector] public MonoBehaviour[] scripts43;
    [HideInInspector] public bool[] estados43;

    [Header("Diagnostico")]
    public bool desenharAreaNoSceneView = true;
    public bool mostrarInformacoesNaTela = false;

    private Camera cameraFP;
    private Shader shaderRecorte;
    private bool instalado;
    private bool avisouFalha;
    private readonly Dictionary<Renderer, Material[]> originais = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Renderer, Material[]> copiasPorRenderer = new Dictionary<Renderer, Material[]>();
    private readonly List<Material> temporarios = new List<Material>();
    private bool materiaisDaCameraAplicados;

    private static readonly int IdEnabled = Shader.PropertyToID("_SR44_MaskEnabled");
    private static readonly int IdMatrix = Shader.PropertyToID("_SR44_WorldToScooby");
    private static readonly int IdBoxCenter = Shader.PropertyToID("_SR44_BoxCenterLocal");
    private static readonly int IdBoxSize = Shader.PropertyToID("_SR44_BoxHalfSize");
    private static readonly int IdCamera = Shader.PropertyToID("_SR44_CameraWorld");
    private static readonly int IdNear = Shader.PropertyToID("_SR44_NearRadius");

    private void Awake()
    {
        cameraFP = GetComponent<Camera>();
        if (scoobyRaiz == null)
        {
            Transform t = transform;
            while (t != null)
            {
                if (t.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) { scoobyRaiz = t; break; }
                t = t.parent;
            }
        }
        if (scoobyVisual == null && scoobyRaiz != null)
        {
            foreach (Transform t in scoobyRaiz.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Scooby_Visual3D" || t.name == "Scooby_GameRig")
                { scoobyVisual = t; break; }
            }
        }
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        RenderPipelineManager.beginCameraRendering += AoIniciarRenderizacao;
        RenderPipelineManager.endCameraRendering += AoFinalizarRenderizacao;
        InstalarMateriaisTemporarios();
    }

    private void Start()
    {
        if (Application.isPlaying && !instalado) InstalarMateriaisTemporarios();
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AoIniciarRenderizacao;
        RenderPipelineManager.endCameraRendering -= AoFinalizarRenderizacao;
        Shader.SetGlobalFloat(IdEnabled, 0f);
        RestaurarMateriais();
    }

    private void OnDestroy()
    {
        Shader.SetGlobalFloat(IdEnabled, 0f);
        RestaurarMateriais();
    }

    private void InstalarMateriaisTemporarios()
    {
        if (!Application.isPlaying || instalado || scoobyVisual == null) return;
        shaderRecorte = Shader.Find("SausageRun/Scooby44_RecortePrimeiraPessoa");
        if (shaderRecorte == null || !shaderRecorte.isSupported)
        {
            if (!avisouFalha)
            {
                avisouFalha = true;
                Debug.LogError("[Scooby 44] Shader da correcao 44 nao encontrado/suportado. " +
                    "Nenhum material foi alterado. Confira o arquivo .shader e a compilacao URP.", this);
            }
            return;
        }

        Renderer[] rend = scoobyVisual.GetComponentsInChildren<Renderer>(true);
        int qtd = 0;
        foreach (Renderer r in rend)
        {
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            if (preservarMalhasDistantes && NomeEhDetalhePreservado(r.name)) continue;
            Material[] m = r.sharedMaterials;
            if (m == null || m.Length == 0) continue;
            Material[] alterados = new Material[m.Length];
            bool mudou = false;

            for (int i = 0; i < m.Length; i++)
            {
                Material original = m[i];
                if (original == null) continue;
                Material copia = new Material(shaderRecorte);
                copia.name = "Scooby44_Temporario_" + original.name;
                TransferirAspecto(original, copia);
                temporarios.Add(copia);
                alterados[i] = copia;
                mudou = true;
            }
            if (!mudou) continue;
            originais[r] = m;
            for (int i = 0; i < m.Length; i++)
                if (alterados[i] == null) alterados[i] = m[i];
            // Guardar somente as COPIAS. O renderer permanece com os materiais
            // originais ate comecar a renderizacao da camera em primeira pessoa.
            copiasPorRenderer[r] = alterados;
            qtd++;
        }
        instalado = qtd > 0;
        if (instalado) Debug.Log("[Scooby 44] Protecao FP instalada em " + qtd +
            " Renderers; sem alterar cena, camera, WASD ou materiais originais.", this);
        else if (!avisouFalha)
        {
            avisouFalha = true;
            Debug.LogWarning("[Scooby 44] Nenhum Renderer adequado encontrado abaixo de Scooby_Visual3D. " +
                "Confira a referencia do modelo no Inspector.", this);
        }
    }

    private static bool NomeEhDetalhePreservado(string nome)
    {
        string s = nome.ToLowerInvariant();
        return s.Contains("olho") || s.Contains("eye") || s.Contains("nariz") ||
               s.Contains("nose") || s.Contains("focinho") || s.Contains("muzzle") ||
               s.Contains("pata") || s.Contains("paw") || s.Contains("claw") ||
               s.Contains("unha") || s.Contains("dente") || s.Contains("tooth") ||
               s.Contains("boca") || s.Contains("tongue") || s.Contains("lingua");
    }

    private void TransferirAspecto(Material original, Material destino)
    {
        Color cor = Color.white;
        if (original.HasProperty("_BaseColor")) cor = original.GetColor("_BaseColor");
        else if (original.HasProperty("_Color")) cor = original.GetColor("_Color");
        destino.SetColor("_BaseColor", cor);

        Texture textura = null;
        if (original.HasProperty("_BaseMap")) textura = original.GetTexture("_BaseMap");
        if (textura == null && original.HasProperty("_MainTex")) textura = original.GetTexture("_MainTex");
        if (textura != null) destino.SetTexture("_BaseMap", textura);

        string p = original.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        if (original.HasProperty(p))
        {
            destino.SetTextureScale("_BaseMap", original.GetTextureScale(p));
            destino.SetTextureOffset("_BaseMap", original.GetTextureOffset(p));
        }
        destino.SetFloat("_SR44_VertexColorWeight", usarCoresDosVertices ? 1f : 0f);
        destino.SetFloat("_SR44_AlphaCutoff", Mathf.Clamp01(alphaCutoff));
    }

    private void AplicarMateriaisApenasNestaCamera()
    {
        if (materiaisDaCameraAplicados) return;
        foreach (KeyValuePair<Renderer, Material[]> par in copiasPorRenderer)
            if (par.Key != null) par.Key.sharedMaterials = par.Value;
        materiaisDaCameraAplicados = true;
    }

    private void RestaurarMateriaisDaCamera()
    {
        if (!materiaisDaCameraAplicados) return;
        foreach (KeyValuePair<Renderer, Material[]> par in originais)
            if (par.Key != null) par.Key.sharedMaterials = par.Value;
        materiaisDaCameraAplicados = false;
    }

    private void RestaurarMateriais()
    {
        RestaurarMateriaisDaCamera();
        originais.Clear();
        copiasPorRenderer.Clear();
        for (int i = 0; i < temporarios.Count; i++)
        {
            Material m = temporarios[i];
            if (m == null) continue;
            if (Application.isPlaying) Destroy(m);
            else DestroyImmediate(m);
        }
        temporarios.Clear();
        instalado = false;
    }

    private void AoIniciarRenderizacao(ScriptableRenderContext contexto, Camera camera)
    {
        if (!instalado || !isActiveAndEnabled || camera != cameraFP || scoobyRaiz == null ||
            cameraFP == null || !cameraFP.isActiveAndEnabled)
        {
            RestaurarMateriaisDaCamera();
            Shader.SetGlobalFloat(IdEnabled, 0f);
            return;
        }
        AplicarMateriaisApenasNestaCamera();

        // Volume em coordenadas da RAIZ, nao da rotacao da lente: fica estavel ao olhar para baixo.
        Vector3 cameraLocal = scoobyRaiz.InverseTransformPoint(camera.transform.position);
        Vector3 centroLocal = cameraLocal + deslocamentoCentro;
        Vector3 tamanho = new Vector3(Mathf.Max(0.02f, meiaExtensao.x),
                                      Mathf.Max(0.02f, meiaExtensao.y),
                                      Mathf.Max(0.02f, meiaExtensao.z));
        Shader.SetGlobalMatrix(IdMatrix, scoobyRaiz.worldToLocalMatrix);
        Shader.SetGlobalVector(IdBoxCenter, new Vector4(centroLocal.x, centroLocal.y, centroLocal.z, 0f));
        Shader.SetGlobalVector(IdBoxSize, new Vector4(tamanho.x, tamanho.y, tamanho.z, 0f));
        Vector3 pos = camera.transform.position;
        Shader.SetGlobalVector(IdCamera, new Vector4(pos.x, pos.y, pos.z, 0f));
        Shader.SetGlobalFloat(IdNear, Mathf.Clamp(raioProximoDaLente, 0f, 0.28f));
        Shader.SetGlobalFloat(IdEnabled, 1f);
    }

    private void AoFinalizarRenderizacao(ScriptableRenderContext contexto, Camera camera)
    {
        if (camera == cameraFP)
        {
            RestaurarMateriaisDaCamera();
            Shader.SetGlobalFloat(IdEnabled, 0f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!desenharAreaNoSceneView || scoobyRaiz == null) return;
        Matrix4x4 antiga = Gizmos.matrix;
        Gizmos.matrix = scoobyRaiz.localToWorldMatrix;
        Vector3 p = scoobyRaiz.InverseTransformPoint(transform.position) + deslocamentoCentro;
        Gizmos.color = new Color(0.14f, 0.88f, 0.80f, 0.9f);
        Gizmos.DrawWireCube(p, 2f * meiaExtensao);
        Gizmos.matrix = antiga;
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarInformacoesNaTela || !Application.isPlaying) return;
        SRV273Proxy_A9C3DD16353E0F.Box("SRV273Proxy_A9C3DD16353E0F_280_0", new Rect(10, Screen.height - 55f, 650f, 32f),
            "Scooby 44: " + (instalado ? "recorte interno ATIVO" : "recorte INATIVO") +
            " | Volume: " + meiaExtensao + " | Camera: " + (cameraFP != null ? cameraFP.name : "nenhuma"));
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_A9C3DD16353E0F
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

