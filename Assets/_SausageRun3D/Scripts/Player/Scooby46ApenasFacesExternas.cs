using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Correcao 46. Usa apenas as MALHAS REAIS do Scooby (nada de nariz/patas falsos).
/// Durante a renderizacao de Scooby_Visao_Olhos, materiais temporarios do
/// personagem usam culling das faces traseiras (Cull Back). Outras cameras
/// continuam usando os materiais originais. Nao toca em Transform nem WASD.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class Scooby46ApenasFacesExternas : MonoBehaviour
{
    [Header("Referencias reais do modelo")]
    public Transform raizScooby;
    public Transform modeloReal;

    [Header("Renderizacao somente desta camera")]
    [Tooltip("Se o shader original nao tiver controle de faces, usar URP/Lit como alternativa temporaria.")]
    public bool usarFallbackParaShaderSemCull = true;
    [Tooltip("Avisar no Console quando um material nao puder forcar Cull Back.")]
    public bool mostrarAvisos = true;

    private Camera cameraFP;
    private bool preparado;
    private bool alternou;
    private readonly Dictionary<Renderer, Material[]> originais = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Renderer, Material[]> exteriores = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Material, Material> copias = new Dictionary<Material, Material>();
    private readonly HashSet<string> avisosDados = new HashSet<string>();

    private void Awake()
    {
        cameraFP = GetComponent<Camera>();
        LocalizarReferencias();
    }

    private void OnEnable()
    {
        cameraFP = GetComponent<Camera>();
        if (!Application.isPlaying) return;
        RenderPipelineManager.beginCameraRendering += IniciarRenderizacao;
        RenderPipelineManager.endCameraRendering += EncerrarRenderizacao;
        Preparar();
    }

    private void Start()
    {
        if (Application.isPlaying) Preparar();
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= IniciarRenderizacao;
        RenderPipelineManager.endCameraRendering -= EncerrarRenderizacao;
        RestaurarMateriais();
        LiberarCopias();
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= IniciarRenderizacao;
        RenderPipelineManager.endCameraRendering -= EncerrarRenderizacao;
        RestaurarMateriais();
        LiberarCopias();
    }

    private void LocalizarReferencias()
    {
        if (raizScooby == null)
        {
            Transform t = transform;
            while (t != null)
            {
                if (string.Equals(t.name, "Scooby", StringComparison.OrdinalIgnoreCase))
                {
                    raizScooby = t;
                    break;
                }
                t = t.parent;
            }
        }
        if (modeloReal == null && raizScooby != null)
        {
            foreach (Transform t in raizScooby.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Scooby_Visual3D") { modeloReal = t; break; }
            }
            if (modeloReal == null)
                foreach (Transform t in raizScooby.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Scooby_GameRig") { modeloReal = t; break; }
        }
    }

    private void Preparar()
    {
        if (!Application.isPlaying || preparado) return;
        LocalizarReferencias();
        if (modeloReal == null)
        {
            Avisar("Nao encontrei Scooby_Visual3D/Scooby_GameRig. Nenhuma malha foi modificada.");
            return;
        }
        foreach (Renderer rendererReal in modeloReal.GetComponentsInChildren<Renderer>(true))
        {
            if (rendererReal == null || !(rendererReal is MeshRenderer || rendererReal is SkinnedMeshRenderer)) continue;
            if (rendererReal.name.StartsWith("45_", StringComparison.OrdinalIgnoreCase)) continue;
            Material[] materiais = rendererReal.sharedMaterials;
            if (materiais == null || materiais.Length == 0) continue;
            Material[] apenasExternos = new Material[materiais.Length];
            for (int i = 0; i < materiais.Length; i++)
            {
                Material src = materiais[i];
                if (src == null) continue;
                Material destino;
                if (!copias.TryGetValue(src, out destino))
                {
                    destino = CriarMaterialExterno(src);
                    if (destino != null) copias.Add(src, destino);
                }
                apenasExternos[i] = destino != null ? destino : src;
            }
            originais[rendererReal] = materiais;
            exteriores[rendererReal] = apenasExternos;
        }
        preparado = originais.Count > 0;
        if (!preparado) Avisar("Nenhum Renderer de Scooby encontrado no modelo real.");
    }

    private Material CriarMaterialExterno(Material original)
    {
        Material copia = new Material(original);
        copia.name = "46_Externo_SomenteFP_" + original.name;
        // Valores de UnityEngine.Rendering.CullMode: Off=0, Front=1, Back=2.
        if (copia.HasProperty("_Cull")) copia.SetFloat("_Cull", 2f);
        else if (copia.HasProperty("_CullMode")) copia.SetFloat("_CullMode", 2f);
        else if (copia.HasProperty("_RenderFace")) copia.SetFloat("_RenderFace", 2f);
        else if (usarFallbackParaShaderSemCull)
        {
            Material substituto = CriarFallbackLit(original);
            if (substituto != null)
            {
                Destroy(copia);
                return substituto;
            }
            Avisar("Shader sem propriedade de culling: " + original.shader.name +
                ". Essa parte ainda pode ter dupla face.");
        }
        else Avisar("Shader sem propriedade de culling: " + original.shader.name);

        copia.doubleSidedGI = false;
        copia.DisableKeyword("_DOUBLESIDED_ON");
        return copia;
    }

    private Material CriarFallbackLit(Material anterior)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) return null;
        Material m = new Material(shader);
        m.name = "46_Externo_FallbackURP_" + anterior.name;
        Color cor = anterior.HasProperty("_BaseColor") ? anterior.GetColor("_BaseColor") :
                    anterior.HasProperty("_Color") ? anterior.GetColor("_Color") : Color.white;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        Texture mapa = anterior.HasProperty("_BaseMap") ? anterior.GetTexture("_BaseMap") : null;
        if (mapa == null && anterior.HasProperty("_MainTex")) mapa = anterior.GetTexture("_MainTex");
        if (mapa != null && m.HasProperty("_BaseMap"))
        {
            m.SetTexture("_BaseMap", mapa);
            string id = anterior.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            if (anterior.HasProperty(id))
            {
                m.SetTextureScale("_BaseMap", anterior.GetTextureScale(id));
                m.SetTextureOffset("_BaseMap", anterior.GetTextureOffset(id));
            }
        }
        if (anterior.HasProperty("_Metallic") && m.HasProperty("_Metallic"))
            m.SetFloat("_Metallic", anterior.GetFloat("_Metallic"));
        if (anterior.HasProperty("_Smoothness") && m.HasProperty("_Smoothness"))
            m.SetFloat("_Smoothness", anterior.GetFloat("_Smoothness"));
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 2f);
        m.doubleSidedGI = false;
        Avisar("Material " + anterior.name + " utiliza shader sem Cull configuravel; " +
               "apenas nesta camera sera renderizado usando URP/Lit.");
        return m;
    }

    private void IniciarRenderizacao(ScriptableRenderContext contexto, Camera cam)
    {
        if (!Application.isPlaying || cam != cameraFP || !isActiveAndEnabled) return;
        if (!preparado) Preparar();
        if (!preparado || alternou) return;
        foreach (var par in exteriores)
        {
            if (par.Key != null) par.Key.sharedMaterials = par.Value;
        }
        alternou = true;
    }

    private void EncerrarRenderizacao(ScriptableRenderContext contexto, Camera cam)
    {
        if (cam == cameraFP) RestaurarMateriais();
    }

    private void RestaurarMateriais()
    {
        if (!alternou) return;
        foreach (var par in originais)
        {
            if (par.Key != null) par.Key.sharedMaterials = par.Value;
        }
        alternou = false;
    }

    private void LiberarCopias()
    {
        if (Application.isPlaying)
            foreach (var par in copias)
                if (par.Value != null) Destroy(par.Value);
        copias.Clear();
        originais.Clear();
        exteriores.Clear();
        preparado = false;
    }

    private void Avisar(string mensagem)
    {
        if (!mostrarAvisos || !avisosDados.Add(mensagem)) return;
        Debug.LogWarning("[Scooby 46] " + mensagem, this);
    }
}
