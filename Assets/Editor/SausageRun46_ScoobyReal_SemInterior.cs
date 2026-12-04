#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Reverte especificamente o ocultamento total do Scooby feito pela 45,
/// remove focinho/patas artificiais e habilita Cull Back das faces internas
/// apenas para a camera dos olhos. Nao reposiciona cameras nem mexe em WASD.
/// </summary>
public sealed class SausageRun46_ScoobyReal_SemInterior : EditorWindow
{
    private Transform scooby;
    private Transform visual;
    private Camera olhos;
    private string situacao = "";
    private Vector2 scroll;
    private bool fallbackURP = true;

    [MenuItem("Sausage Run/46 - Scooby REAL sem interior (reverter 45)", false, 460)]
    [MenuItem("Tools/Sausage Run/46 - Scooby REAL sem interior", false, 460)]
    public static void Abrir()
    {
        SausageRun46_ScoobyReal_SemInterior w = GetWindow<SausageRun46_ScoobyReal_SemInterior>(
            false, "Scooby 46 - modelo real", true);
        w.minSize = new Vector2(580, 430);
        w.Localizar();
        w.Show();
    }

    private static Transform Buscar(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private static MonoBehaviour EncontrarScript(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true))
            if (m != null && m.GetType().Name == nome) return m;
        return null;
    }

    private void Localizar()
    {
        scooby = null;
        visual = null;
        olhos = null;
        Scene cena = SceneManager.GetActiveScene();
        if (cena.IsValid())
        {
            foreach (GameObject raiz in cena.GetRootGameObjects())
            {
                foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Scooby") { scooby = t; break; }
                }
                if (scooby != null) break;
            }
        }
        if (scooby == null)
        {
            situacao = "Nao encontrei Scooby na cena ativa.";
            return;
        }
        visual = Buscar(scooby, "Scooby_Visual3D");
        if (visual == null) visual = Buscar(scooby, "Scooby_GameRig");
        Transform cameraGo = Buscar(scooby, "Scooby_Visao_Olhos");
        if (cameraGo != null) olhos = cameraGo.GetComponent<Camera>();
        int qtd = visual != null ? visual.GetComponentsInChildren<Renderer>(true).Length : 0;
        MonoBehaviour c45 = EncontrarScript(scooby, "Scooby45VisaoExterna");
        situacao = "Scooby: " + scooby.name +
                   " | Modelo real: " + (visual != null ? visual.name : "NAO ENCONTRADO") +
                   " | Camera: " + (olhos != null ? olhos.name : "NAO ENCONTRADA") +
                   " | Renderers reais: " + qtd +
                   " | Etapa 45 ativa/instalada: " + (c45 != null ? "SIM" : "nao");
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Label("CORRECAO 46 | Usar SOMENTE o modelo real do Scooby", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Desfaz o desaparecimento do modelo na Camera Scooby_Visao_Olhos. " +
            "Remove representacoes artificiais (focinho e patas) criadas pela etapa 45. " +
            "O modelo FBX verdadeiro volta a aparecer e suas faces traseiras deixam de ser desenhadas " +
            "apenas para a camera dos olhos.\n\n" +
            "NAO modifica WASD, cameras (posicao/rotacao/FOV), agachamento, " +
            "mordida, Maria, objetos nem cena fora do Scooby.", MessageType.Info);
        if (GUILayout.Button("1. LOCALIZAR SCOOBY E CAMERA", GUILayout.Height(31))) Localizar();
        EditorGUILayout.HelpBox(situacao, MessageType.None);
        scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        visual = (Transform)EditorGUILayout.ObjectField("Modelo real Blender", visual, typeof(Transform), true);
        olhos = (Camera)EditorGUILayout.ObjectField("Camera dos olhos", olhos, typeof(Camera), true);
        fallbackURP = EditorGUILayout.ToggleLeft("Usar URP/Lit apenas se shader nao permitir Cull Back (pode ajustar aparencia)", fallbackURP);
        if (olhos != null)
        {
            EditorGUILayout.LabelField("Camera ativa", olhos.isActiveAndEnabled ? "Sim" : "Nao");
            EditorGUILayout.LabelField("Mascara atual", olhos.cullingMask.ToString());
        }
        if (visual != null)
        {
            int qtd = visual.GetComponentsInChildren<Renderer>(true).Length;
            EditorGUILayout.LabelField("Malhas do Scooby real", qtd.ToString());
        }
        EditorGUILayout.HelpBox(
            "Apenas Cull Back nao consegue mostrar a superficie EXTERNA de um focinho " +
            "que esteja atras de geometria ou de uma camera fisicamente dentro da cabeca. " +
            "Este reparo NAO inventa nariz nem oculta o Scooby inteiro; se o FBX " +
            "tiver faces invertidas, corrija as normais no Blender.", MessageType.Warning);
        bool valido = scooby != null && visual != null && olhos != null &&
                      olhos.transform.IsChildOf(scooby) && visual.IsChildOf(scooby) &&
                      !EditorApplication.isPlaying;
        using (new EditorGUI.DisabledScope(!valido))
        {
            if (GUILayout.Button("2. CRIAR BACKUP E RESTAURAR MODELO REAL (REMOVER 45)", GUILayout.Height(48)))
                Aplicar();
        }
        if (EditorApplication.isPlaying)
            EditorGUILayout.HelpBox("Saia do Play Mode antes de aplicar.", MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }

    private static T[] LerCampo<T>(MonoBehaviour componente, string campo)
    {
        if (componente == null) return null;
        FieldInfo fi = componente.GetType().GetField(campo, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (fi == null) return null;
        return fi.GetValue(componente) as T[];
    }

    private static bool FazerBackup(Scene cena)
    {
        if (string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Scooby 46", "Salve a cena antes de instalar.", "OK");
            return false;
        }
        if (!EditorSceneManager.SaveScene(cena)) return false;
        const string dir = "Assets/_SausageRun3D/Backups/Correcao46";
        Directory.CreateDirectory(dir);
        string nome = Path.GetFileNameWithoutExtension(cena.path);
        string backup = dir + "/" + nome + "_antes46_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff") + ".unity";
        AssetDatabase.Refresh();
        if (!AssetDatabase.CopyAsset(cena.path, backup))
        {
            EditorUtility.DisplayDialog("Scooby 46", "Falha ao criar backup da cena. Operacao cancelada.", "OK");
            return false;
        }
        Debug.Log("[Scooby 46] Backup da cena: " + backup);
        return true;
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying || scooby == null || visual == null || olhos == null) return;
        if (!EditorUtility.DisplayDialog("Scooby 46",
            "Restaurar o modelo verdadeiro para a camera Scooby_Visao_Olhos?\n\n" +
            "- Remover o componente e os visuais artificiais da Etapa 45\n" +
            "- Restaurar layers e renderizacao dos objetos REAIS\n" +
            "- Desativar recorte excessivo da Etapa 44\n" +
            "- Adicionar protecao Cull Back SOMENTE na camera dos olhos\n" +
            "- NAO tocar na posicao, rotacao, sensibilidade ou WASD\n\n" +
            "Um backup sera criado primeiro.", "CRIAR BACKUP E REPARAR", "CANCELAR")) return;

        Scene cena = scooby.gameObject.scene;
        if (!FazerBackup(cena)) return;
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Scooby 46 - restaurar modelo verdadeiro");
        MonoBehaviour componente45 = EncontrarScript(scooby, "Scooby45VisaoExterna");
        int layer45 = LayerMask.NameToLayer("Scooby45_CorpoCompleto");
        int layerView = LayerMask.NameToLayer("Scooby45_ExteriorFP");

        // Recupera exatamente as layers salvas pela instalacao 45.
        if (componente45 != null)
        {
            GameObject[] objetos = LerCampo<GameObject>(componente45, "objetosOriginais");
            int[] camadas = LerCampo<int>(componente45, "camadasOriginais");
            if (objetos != null && camadas != null)
            {
                for (int i = 0; i < Mathf.Min(objetos.Length, camadas.Length); i++)
                {
                    if (objetos[i] == null) continue;
                    Undo.RecordObject(objetos[i], "Restaurar layer da malha real Scooby");
                    objetos[i].layer = camadas[i];
                }
            }
            Camera[] camerasAntigas = LerCampo<Camera>(componente45, "camerasAnteriores");
            int[] mascarasAntigas = LerCampo<int>(componente45, "mascarasAnteriores");
            if (camerasAntigas != null && mascarasAntigas != null)
            {
                for (int i = 0; i < Mathf.Min(camerasAntigas.Length, mascarasAntigas.Length); i++)
                {
                    if (camerasAntigas[i] == null) continue;
                    Undo.RecordObject(camerasAntigas[i], "Restaurar mascara previa 45");
                    // A etapa 45 modificou estas mascaras. Restaurar o estado registrado.
                    camerasAntigas[i].cullingMask = mascarasAntigas[i];
                }
            }
            Undo.DestroyObjectImmediate(componente45);
        }

        // Se o backup da etapa 45 estiver ausente, ainda desfaz as layers colocadas por ela.
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (r.gameObject.layer == layer45)
            {
                Undo.RecordObject(r.gameObject, "Recuperar layer visual Scooby");
                r.gameObject.layer = visual.gameObject.layer != layer45 ? visual.gameObject.layer : scooby.gameObject.layer;
            }
            if (r.forceRenderingOff)
            {
                Undo.RecordObject(r, "Reexibir mesh original Scooby");
                r.forceRenderingOff = false;
            }
        }

        // Exclusivamente objetos auxiliares identificaveis da ETAPA 45.
        Transform[] filhos = scooby.GetComponentsInChildren<Transform>(true);
        int objetosArtificiais = 0;
        for (int i = filhos.Length - 1; i >= 0; i--)
        {
            Transform t = filhos[i];
            if (t == null || t == scooby || t == visual) continue;
            if (t.name == "45_Scooby_Exterior_Apenas_PrimeiraPessoa")
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                objetosArtificiais++;
            }
        }

        // O shader 44 recortava frontal/nariz: desativar apenas o controlador 44.
        MonoBehaviour c44 = EncontrarScript(scooby, "Scooby44OcultacaoInterna");
        if (c44 != null && c44.enabled)
        {
            Undo.RecordObject(c44, "Desativar recorte invasivo 44");
            c44.enabled = false;
        }

        // A camera precisa VER as layers do SCOOBY REAL, sem proxy artificial.
        Undo.RecordObject(olhos, "Restaurar modelo real na camera olhos");
        int mascara = olhos.cullingMask;
        if (layerView >= 0) mascara &= ~(1 << layerView);
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
            if (r != null) mascara |= 1 << r.gameObject.layer;
        olhos.cullingMask = mascara;

        // Nao mexe no controle 43, 41, no transform da camera nem no movimento.
        Scooby46ApenasFacesExternas sistema = olhos.GetComponent<Scooby46ApenasFacesExternas>();
        if (sistema == null) sistema = Undo.AddComponent<Scooby46ApenasFacesExternas>(olhos.gameObject);
        Undo.RecordObject(sistema, "Configurar renderizacao externa original");
        sistema.raizScooby = scooby;
        sistema.modeloReal = visual;
        sistema.usarFallbackParaShaderSemCull = fallbackURP;
        sistema.enabled = true;
        EditorUtility.SetDirty(sistema);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        Selection.activeObject = olhos.gameObject;
        Localizar();
        EditorUtility.DisplayDialog("Scooby 46 - instalado",
            "Modelo real restaurado para Scooby_Visao_Olhos.\n" +
            "Visuais artificiais removidos: " + objetosArtificiais + "\n" +
            "Regiao de recorte 44 desativada.\n" +
            "Cull Back configurado so para renderizacao desta camera.\n\n" +
            "Nao houve mudanca em posicao/rotacao/FOV da camera nem WASD.\n" +
            "Teste em Play Mode. Se o focinho continuar fora do enquadramento, " +
            "isso indica uma limitacao geometrica do ponto de vista no FBX, " +
            "nao uma malha escondida pela etapa 45.", "OK");
    }
}
#endif
