#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stage 56C: diagnostic + minimal, reversible repair for the real Scooby mesh
/// rendered by Scooby_Visao_Olhos. Does not invent geometry or move the camera.
/// Compiles independently of stages 54,55,56 and therefore can be used even if
/// their components are no longer present in the scene.
/// </summary>
public sealed class SausageRun56C_RecuperarRenderReal : EditorWindow
{
    private Transform scooby;
    private Camera olhos;
    private SkinnedMeshRenderer pele;
    private bool desativarLegados = true;
    private bool desativarCameraDuplicada = true;
    private Vector2 rolagem;
    private string ultimoRelatorio = "Execute ANALISAR para verificar a renderizacao da malha real.";
    private string ultimoBackup = "";

    [MenuItem("Sausage Run/56C - Diagnosticar e restaurar modelo 3D REAL na camera", false, 563)]
    private static void AbrirMenu() { GetWindow<SausageRun56C_RecuperarRenderReal>("Scooby 56C - Render Real"); }

    [MenuItem("Tools/Scooby/56C - Restaurar Scooby real (alternativo)")]
    private static void AbrirTools() { AbrirMenu(); }

    [MenuItem("Assets/Sausage Run/56C - Abrir diagnostico Scooby real")]
    private static void AbrirAssets() { AbrirMenu(); }

    private static IEnumerable<Transform> TodaCena(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject root in cena.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) yield return t;
    }

    private static Transform Buscar(Scene cena, string nome)
    {
        foreach (Transform t in TodaCena(cena)) if (t.name == nome) return t;
        return null;
    }

    private static bool EhOcultadorAnterior(string nome)
    {
        switch (nome)
        {
            case "SR55OcultarCorpoApenasOlhos":
            case "SR55VisaoEsboco":
            case "SR54FocinhoPersistente":
            case "Scooby44OcultacaoInterna":
            case "Scooby45VisaoExterna":
            case "Scooby46ApenasFacesExternas":
            case "Scooby47SomenteMalhaOriginalNaCamera":
                return true;
            default: return false;
        }
    }

    private void Detectar()
    {
        Scene cena = SceneManager.GetActiveScene();
        scooby = Buscar(cena, "Scooby");
        Transform ct = Buscar(cena, "Scooby_Visao_Olhos");
        olhos = ct != null ? ct.GetComponent<Camera>() : null;
        pele = null;
        Transform visual = Buscar(cena, "Scooby_Visual3D");
        if (visual != null)
        {
            foreach (SkinnedMeshRenderer r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && (pele == null || r.sharedMesh.vertexCount > pele.sharedMesh.vertexCount)) pele = r;
        }
        if (pele == null && scooby != null)
        {
            foreach (SkinnedMeshRenderer r in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && (pele == null || r.sharedMesh.vertexCount > pele.sharedMesh.vertexCount)) pele = r;
        }
    }

    private void OnEnable() { Detectar(); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("56C | RECUPERAR RENDER DO MESH ORIGINAL", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("A Scene View mostra o Scooby, mas a Game View nao mostra focinho/orelhas/patas. " +
            "A primeira verificacao deve ser Renderer, Layer/Culling Mask e scripts antigos de ocultacao. " +
            "Esta ferramenta NAO move a camera, NAO modifica o FBX ou mesh e NAO cria partes artificiais.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR COMPONENTES", GUILayout.Height(30))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        pele = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh (original)", pele, typeof(SkinnedMeshRenderer), true);
        desativarLegados = EditorGUILayout.ToggleLeft("Desativar scripts ANTIGOS que ocultam/recortam o modelo (54, 55, 44-47)", desativarLegados);
        desativarCameraDuplicada = EditorGUILayout.ToggleLeft("Desativar CameraScooby/Main Camera duplicada, se houver", desativarCameraDuplicada);
        if (GUILayout.Button("2. ANALISAR MASCARAS, RENDERER E CAMPO DE VISAO", GUILayout.Height(35))) Analisar();
        using (new EditorGUI.DisabledScope(scooby == null || olhos == null || pele == null || EditorApplication.isPlaying))
            if (GUILayout.Button("3. FAZER BACKUP E RESTAURAR VISIBILIDADE DO MESH REAL", GUILayout.Height(45))) Reparar();
        if (GUILayout.Button("FOCAR CAMERA NA SCENE VIEW (SEM MODIFICAR)") && olhos != null)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null) { view.LookAt(olhos.transform.position, olhos.transform.rotation, 0.3f); view.Repaint(); }
        }
        if (GUILayout.Button("COPIAR RELATORIO")) EditorGUIUtility.systemCopyBuffer = ultimoRelatorio;
        if (!String.IsNullOrEmpty(ultimoBackup)) EditorGUILayout.HelpBox("Backup: " + ultimoBackup, MessageType.None);
        rolagem = EditorGUILayout.BeginScrollView(rolagem);
        EditorGUILayout.TextArea(ultimoRelatorio, GUILayout.MinHeight(230));
        EditorGUILayout.EndScrollView();
    }

    private string GerarRelatorio()
    {
        var sb = new StringBuilder(2200);
        sb.AppendLine("=== SCOOBY 56C / DIAGNOSTICO DO ESTADO ATUAL ===");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().path);
        sb.AppendLine("Scooby: " + (scooby ? scooby.name : "AUSENTE"));
        sb.AppendLine("Camera: " + (olhos ? olhos.name : "AUSENTE"));
        sb.AppendLine("Skinned mesh: " + (pele ? pele.name : "AUSENTE"));
        if (scooby && olhos)
        {
            Vector3 p = scooby.InverseTransformPoint(olhos.transform.position);
            Vector3 f = scooby.InverseTransformDirection(olhos.transform.forward);
            sb.AppendLine("Camera local Scooby: " + p.ToString("F4") + " | distancia a raiz: " + p.magnitude.ToString("F3"));
            sb.AppendLine("Direcao camera no Scooby: " + f.ToString("F3") + " | +Z dot: " + Vector3.Dot(f.normalized, Vector3.forward).ToString("F3"));
            sb.AppendLine("Camera.enabled=" + olhos.enabled + ", active=" + olhos.gameObject.activeInHierarchy +
                ", FOV=" + olhos.fieldOfView.ToString("F1") + ", Near=" + olhos.nearClipPlane.ToString("F4") +
                ", mask=" + olhos.cullingMask);
        }
        if (pele)
        {
            bool mascara = olhos && (olhos.cullingMask & (1 << pele.gameObject.layer)) != 0;
            sb.AppendLine("Mesh asset: " + (pele.sharedMesh ? pele.sharedMesh.name : "AUSENTE"));
            sb.AppendLine("Renderer.enabled=" + pele.enabled + ", active=" + pele.gameObject.activeInHierarchy +
                ", forceRenderingOff=" + pele.forceRenderingOff + ", layer=" + LayerMask.LayerToName(pele.gameObject.layer) +
                " [" + pele.gameObject.layer + "]");
            sb.AppendLine("Camera inclui layer da malha: " + mascara);
            if (olhos)
            {
                bool boundsIn = GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(olhos), pele.bounds);
                Vector3 center = olhos.WorldToViewportPoint(pele.bounds.center);
                sb.AppendLine("Bounds deformados no frustum: " + boundsIn);
                sb.AppendLine("Centro dos bounds em viewport: " + center.ToString("F3") + " (Z > 0 = na frente da lente)");
                sb.AppendLine("Camera dentro do AABB do Scooby: " + pele.bounds.Contains(olhos.transform.position) +
                    " (indicativo, NAO prova interior da malha)");
            }
            if (!pele.enabled || !pele.gameObject.activeInHierarchy || pele.forceRenderingOff || !mascara)
                sb.AppendLine("ALERTA: PELO MENOS UMA CONDICAO DE RENDERIZACAO ESTA BLOQUEANDO O MESH REAL.");
        }
        if (scooby)
        {
            sb.AppendLine("-- Scripts de camara/ocultacao na hierarquia --");
            foreach (MonoBehaviour mb in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string type = mb.GetType().Name;
                if (type.IndexOf("Camera", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("Olhar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.StartsWith("SR5", StringComparison.Ordinal) ||
                    EhOcultadorAnterior(type))
                    sb.AppendLine((mb.enabled ? "ATIVO   " : "inativo ") + type + " @ " + mb.name);
            }
        }
        sb.AppendLine("Observacao: se o mesh estiver habilitado mas fora do frustum, NAO corrija com overlays ou movendo a camera aleatoriamente.");
        sb.AppendLine("Os dados acima descrevem o estado inspecionado (Edit Mode ou Play Mode). Nenhuma geometria foi alterada.");
        return sb.ToString();
    }

    private void Analisar()
    {
        Detectar();
        ultimoRelatorio = GerarRelatorio();
        Debug.Log("[Scooby56C] " + ultimoRelatorio, olhos);
        Repaint();
    }

    private static void Registrar(Behaviour b, bool ativo, string descricao)
    {
        if (b == null || b.enabled == ativo) return;
        Undo.RecordObject(b, descricao);
        b.enabled = ativo;
        EditorUtility.SetDirty(b);
    }

    private void Reparar()
    {
        if (EditorApplication.isPlaying) return;
        Detectar();
        Scene cena = SceneManager.GetActiveScene();
        if (scooby == null || olhos == null || pele == null || !cena.IsValid() || String.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Scooby 56C", "Salve a cena e confirme Scooby, Camera e SkinnedMeshRenderer antes de prosseguir.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 56C - Confirmacao",
            "Restaurar a VISIBILIDADE do Scooby_Mesh real na Scooby_Visao_Olhos?\n\n" +
            "A camera e o FBX NAO serao movidos ou alterados. Backup da cena sera criado. " +
            "A reparacao nao garante que as partes do corpo ja estejam dentro do enquadramento.",
            "FAZER BACKUP E REPARAR", "Cancelar")) return;
        string pasta = "Assets/SausageRun56/Backups";
        Directory.CreateDirectory(pasta);
        string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes56C.unity");
        File.Copy(cena.path, backup);
        AssetDatabase.ImportAsset(backup);
        ultimoBackup = backup;
        Undo.IncrementCurrentGroup();
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Scooby56C: Recuperar renderer real em primeira pessoa");
        if (desativarLegados)
        {
            foreach (Transform t in TodaCena(cena))
            {
                foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
                    if (mb != null && mb.enabled && EhOcultadorAnterior(mb.GetType().Name))
                        Registrar(mb, false, "56C: desativar ocultacao/recorte antigo");
            }
        }
        Transform canvas55 = Buscar(cena, "SR55_TelaOlhos_Scooby");
        if (canvas55 != null && canvas55.gameObject.activeSelf)
        {
            Undo.RecordObject(canvas55.gameObject, "56C: remover desenho 2D 55 da Camera");
            canvas55.gameObject.SetActive(false);
        }
        Transform focinho54 = Buscar(cena, "SR54_Focinho_Original_FP");
        if (focinho54 != null && focinho54.gameObject.activeSelf)
        {
            Undo.RecordObject(focinho54.gameObject, "56C: ocultar nariz postico 54");
            focinho54.gameObject.SetActive(false);
        }
        Undo.RecordObject(pele, "56C: habilitar renderer Skinned original");
        pele.enabled = true;
        pele.forceRenderingOff = false;
        EditorUtility.SetDirty(pele);
        Undo.RecordObject(olhos, "56C: reabilitar layer do Scooby no CullingMask");
        olhos.enabled = true;
        olhos.cullingMask |= 1 << pele.gameObject.layer;
        olhos.cullingMask |= 1 << 0;
        EditorUtility.SetDirty(olhos);
        if (desativarCameraDuplicada)
        {
            foreach (Transform t in TodaCena(cena))
            {
                Camera c = t.GetComponent<Camera>();
                if (c == null || c == olhos || (t.name != "CameraScooby" && t.name != "Main Camera")) continue;
                Registrar(c, false, "56C: segunda camera do Scooby desativada");
                AudioListener a = c.GetComponent<AudioListener>();
                Registrar(a, false, "56C: audio listener duplicado desativado");
            }
        }
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        ultimoRelatorio = "REPARO DE VISIBILIDADE APLICADO COM BACKUP: " + backup + "\n\n" + GerarRelatorio() +
                          "\nTESTE PENDENTE: Play Mode, olhar frente/cima/baixo e checar proximidade da lente a malha. " +
                          "O reparo nao promete enquadramento anatômico se a camera estiver fora do frustum do focinho.";
        Debug.Log("[Scooby56C] " + ultimoRelatorio, olhos);
        EditorUtility.DisplayDialog("Scooby 56C", "Visibilidade restaurada. Backup: " + backup +
            "\nConfira Play Mode e leia o relatorio na janela.", "OK");
    }
}
#endif
