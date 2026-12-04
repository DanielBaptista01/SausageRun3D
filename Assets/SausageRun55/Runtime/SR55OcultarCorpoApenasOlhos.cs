using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SausageRun55
{
    /// <summary>
    /// Oculta o Scooby original SOMENTE durante a renderizacao de Scooby_Visao_Olhos.
    /// Renderers do corpo continuam presentes nas demais cameras e no Scene View.
    /// Nunca edita layer, Mesh, Material, Rigidbody, Collider ou Animation.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(31990)]
    public sealed class SR55OcultarCorpoApenasOlhos : MonoBehaviour
    {
        public Camera cameraOlhos;
        public Transform scoobyVisual3D;
        public bool ocultarCorpoNaPrimeiraPessoa = true;
        private readonly List<Renderer> renderersCorpo = new List<Renderer>(16);
        private readonly List<bool> estadoAntes = new List<bool>(16);
        private bool duranteRender;

        private void Awake() { if (cameraOlhos == null) cameraOlhos = GetComponent<Camera>(); Localizar(); }
        private void OnEnable()
        {
            if (cameraOlhos == null) cameraOlhos = GetComponent<Camera>();
            Localizar();
            RenderPipelineManager.beginCameraRendering += InicioSRP;
            RenderPipelineManager.endCameraRendering += FimSRP;
            Camera.onPreCull += InicioBuiltIn;
            Camera.onPostRender += FimBuiltIn;
        }
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= InicioSRP;
            RenderPipelineManager.endCameraRendering -= FimSRP;
            Camera.onPreCull -= InicioBuiltIn;
            Camera.onPostRender -= FimBuiltIn;
            Restaurar();
        }
        private void OnDestroy() { Restaurar(); }
        public void Localizar()
        {
            if (duranteRender) Restaurar();
            renderersCorpo.Clear();
            if (scoobyVisual3D == null) return;
            foreach (Renderer r in scoobyVisual3D.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.name.StartsWith("SR55_") || r.name.StartsWith("SR54_Focinho_")) continue;
                renderersCorpo.Add(r);
            }
        }
        private void InicioSRP(ScriptableRenderContext ctx, Camera cam) { Inicio(cam); }
        private void FimSRP(ScriptableRenderContext ctx, Camera cam) { Fim(cam); }
        private void InicioBuiltIn(Camera cam) { Inicio(cam); }
        private void FimBuiltIn(Camera cam) { Fim(cam); }
        private void Inicio(Camera cam)
        {
            if (!ocultarCorpoNaPrimeiraPessoa || duranteRender || cameraOlhos == null || cam != cameraOlhos) return;
            if (renderersCorpo.Count == 0) Localizar();
            estadoAntes.Clear();
            foreach (Renderer r in renderersCorpo)
            {
                if (r == null) { estadoAntes.Add(false); continue; }
                estadoAntes.Add(r.forceRenderingOff);
                r.forceRenderingOff = true;
            }
            duranteRender = true;
        }
        private void Fim(Camera cam) { if (cam == cameraOlhos) Restaurar(); }
        private void Restaurar()
        {
            if (!duranteRender) return;
            for (int i = 0; i < renderersCorpo.Count && i < estadoAntes.Count; i++)
                if (renderersCorpo[i] != null) renderersCorpo[i].forceRenderingOff = estadoAntes[i];
            estadoAntes.Clear();
            duranteRender = false;
        }
    }
}
