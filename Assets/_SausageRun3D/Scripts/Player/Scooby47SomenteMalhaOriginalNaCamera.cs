using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Renderiza, SOMENTE na camera indicada, um subconjunto de triangulos da malha
/// ORIGINAL importada do Blender. Nenhum focinho/pata artificial, sem mover camera,
/// sem alterar os controles. Para outras cameras, restaura a malha integral.
/// O subconjunto e gerado uma unica vez pelo editor, preservando bones/UV/materiais.
/// </summary>
[DisallowMultipleComponent]
public sealed class Scooby47SomenteMalhaOriginalNaCamera : MonoBehaviour
{
    [Header("Camera original do jogo")]
    public Camera cameraDosOlhos;

    [Header("Malha original (sem mudar o FBX)")]
    public SkinnedMeshRenderer malhaAnimada;
    public MeshFilter malhaEstatica;
    public Mesh malhaCompleta;
    public Mesh malhaVisivelEmPrimeiraPessoa;

    [Header("Diagnostico")]
    public bool mostrarDiagnostico;

    private bool trocada;
    private int avisos;

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += InicioURP;
        RenderPipelineManager.endCameraRendering += FimURP;
        Camera.onPreCull += InicioBuiltin;
        Camera.onPostRender += FimBuiltin;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= InicioURP;
        RenderPipelineManager.endCameraRendering -= FimURP;
        Camera.onPreCull -= InicioBuiltin;
        Camera.onPostRender -= FimBuiltin;
        Restaurar();
    }

    private void OnDestroy()
    {
        Restaurar();
    }

    private void InicioURP(ScriptableRenderContext contexto, Camera camera)
    {
        if (GraphicsSettings.currentRenderPipeline != null) Aplicar(camera);
    }

    private void FimURP(ScriptableRenderContext contexto, Camera camera)
    {
        if (GraphicsSettings.currentRenderPipeline != null && camera == cameraDosOlhos) Restaurar();
    }

    private void InicioBuiltin(Camera camera)
    {
        if (GraphicsSettings.currentRenderPipeline == null) Aplicar(camera);
    }

    private void FimBuiltin(Camera camera)
    {
        if (GraphicsSettings.currentRenderPipeline == null && camera == cameraDosOlhos) Restaurar();
    }

    private void Aplicar(Camera camera)
    {
        if (camera != cameraDosOlhos || trocada || malhaVisivelEmPrimeiraPessoa == null || malhaCompleta == null)
            return;

        if (malhaAnimada != null)
        {
            if (malhaAnimada.sharedMesh != malhaCompleta)
            {
                if (mostrarDiagnostico && avisos++ < 2)
                    Debug.LogWarning("[Scooby 47] Outra ferramenta alterou a malha do Scooby. Verifique correcoes anteriores.", this);
                return;
            }
            malhaAnimada.sharedMesh = malhaVisivelEmPrimeiraPessoa;
            trocada = true;
        }
        else if (malhaEstatica != null)
        {
            if (malhaEstatica.sharedMesh != malhaCompleta) return;
            malhaEstatica.sharedMesh = malhaVisivelEmPrimeiraPessoa;
            trocada = true;
        }
    }

    private void Restaurar()
    {
        if (!trocada) return;
        if (malhaAnimada != null) malhaAnimada.sharedMesh = malhaCompleta;
        else if (malhaEstatica != null) malhaEstatica.sharedMesh = malhaCompleta;
        trocada = false;
    }
}
