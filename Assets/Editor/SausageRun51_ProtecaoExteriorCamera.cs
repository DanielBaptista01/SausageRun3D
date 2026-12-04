#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala APENAS a protecao de lente. Nao edita arquivos de gameplay,
/// meshes/FBX, materials, colisores, camera FOV, nem a fisica da sala.
/// </summary>
public sealed class SausageRun51_ProtecaoExteriorCamera : EditorWindow
{
    private Transform scooby;
    private Camera cameraOlhos;
    private bool removerAntigos = true;
    private bool consultaSemCollider = true;
    private bool mostrarDiagnostico;
    private string relatorio = "Detecte a hierarquia e confira os conflitos.";
    private readonly List<MonoBehaviour> conflitos = new List<MonoBehaviour>();
    private readonly List<string> avisos = new List<string>();

    [MenuItem("Sausage Run/51 - Camera: nao atravessar paredes nem objetos")]
    private static void Abrir() => GetWindow<SausageRun51_ProtecaoExteriorCamera>("Scooby 51 - Anti Clipping");

    [MenuItem("Tools/Scooby/51 - Anti clipping de camera (alternativo)")]
    private static void AbrirTools() => Abrir();

    private static bool NomeConflitante(string nome)
    {
        // NAO desativa o controlador de WASD nem a inclinacao vertical 41.
        switch (nome)
        {
            case "ScoobyCabecaLivre40":
            case "ScoobyCamera42Referencia":
            case "ScoobyCamera43PrimeiraPessoa":
            case "Scooby44OcultacaoInterna":
            case "Scooby45VisaoExterna":
            case "Scooby46ApenasFacesExternas":
            case "Scooby47SomenteMalhaOriginalNaCamera":
            case "Scooby48CameraAnatomica":
            case "Scooby48SeguirCabeca":
            case "Scooby49SeguirSuperficieOcular":
                return true;
            default: return false;
        }
    }

    private static Transform Buscar(Scene cena, string nome)
    {
        if (!cena.IsValid() || !cena.isLoaded) return null;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (Transform filho in raiz.GetComponentsInChildren<Transform>(true))
                if (filho.name == nome) return filho;
        return null;
    }

    private void OnEnable() { Detectar(); }

    private void Detectar()
    {
        Scene cena = SceneManager.GetActiveScene();
        scooby = Buscar(cena, "Scooby");
        Transform t = Buscar(cena, "Scooby_Visao_Olhos");
        cameraOlhos = t != null ? t.GetComponent<Camera>() : null;
        conflitos.Clear();
        avisos.Clear();
        if (scooby != null)
        {
            foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && NomeConflitante(b.GetType().Name)) conflitos.Add(b);
        }
        if (scooby == null) avisos.Add("Raiz Scooby nao localizada. Selecione a raiz manualmente.");
        if (cameraOlhos == null) avisos.Add("Scooby_Visao_Olhos nao encontrada. Selecione a Camera manualmente.");
        if (cameraOlhos != null && scooby != null && !cameraOlhos.transform.IsChildOf(scooby))
            avisos.Add("Camera fora da hierarquia Scooby: confira a referencia.");
        if (cameraOlhos != null)
        {
            Camera[] cams = cameraOlhos.gameObject.scene.IsValid()
                ? SceneCameras(cameraOlhos.gameObject.scene) : Array.Empty<Camera>();
            foreach (Camera c in cams)
                if (c != cameraOlhos && c.enabled && (c.name == "CameraScooby" || c.name == "Main Camera"))
                    avisos.Add("Camera possivelmente duplicada ativa: " + c.name + ". Verifique manualmente.");
        }
        relatorio = "Camera/raiz " + (cameraOlhos && scooby ? "localizadas" : "incompletas") +
                    "; controladores legados identificados: " + conflitos.Count + ".";
        Repaint();
    }

    private static Camera[] SceneCameras(Scene cena)
    {
        List<Camera> resultado = new List<Camera>();
        foreach (GameObject go in cena.GetRootGameObjects())
            resultado.AddRange(go.GetComponentsInChildren<Camera>(true));
        return resultado.ToArray();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 51 | LENTE NAO ATRAVESSA CENARIO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A camera sera mantida do lado do Scooby quando aproximar paredes/moveis. " +
            "O WASD, movimentos, orelhas, mesh/FBX, colisores e materiais nao serao alterados. " +
            "Para superfices SEM Collider, cria proxies em cena de fisica PRIVADA somente em Play Mode. " +
            "Nao recorta triangulos nem inventa focinho.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CAMERA, SCOOBY E CONFLITOS", GUILayout.Height(34))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby - raiz", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        consultaSemCollider = EditorGUILayout.ToggleLeft("Analisar malhas estaticas sem Collider (fisica isolada)", consultaSemCollider);
        removerAntigos = EditorGUILayout.ToggleLeft("Desativar controladores antigos de posicao/recorte 40-49", removerAntigos);
        mostrarDiagnostico = EditorGUILayout.ToggleLeft("Mostrar diagnostico no canto inferior da Game View", mostrarDiagnostico);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Conflitos encontrados (nao mexe no WASD)", EditorStyles.boldLabel);
        foreach (MonoBehaviour b in conflitos)
            if (b != null) EditorGUILayout.LabelField((b.enabled ? "ATIVO" : "inativo") + " | " + b.GetType().Name + " | " + b.name);
        foreach (string av in avisos) EditorGUILayout.HelpBox(av, MessageType.Warning);
        EditorGUILayout.HelpBox(relatorio, MessageType.None);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || scooby == null || cameraOlhos == null))
            if (GUILayout.Button("2. FAZER BACKUP E INSTALAR PROTECAO 51", GUILayout.Height(46))) Aplicar();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || cameraOlhos == null ||
                                           cameraOlhos.GetComponent<Scooby51CameraAntiAtravessamento>() == null))
            if (GUILayout.Button("DESINSTALAR SOMENTE A PROTECAO 51", GUILayout.Height(28))) Desinstalar();
        EditorGUILayout.HelpBox(
            "IMPORTANTE: isto protege a LENTE contra superficies com Collider e MeshFilter legivel. " +
            "NAO conserta malhas abertas, normais erradas ou camera ainda dentro do cranio do Scooby. " +
            "Apos instalar, confira os testes no Play Mode. Proxies de malhas nao legiveis sao relatados no Console.", MessageType.Warning);
    }

    private static T Campo<T>(object alvo, string nome) where T : class
    {
        if (alvo == null) return null;
        FieldInfo fi = alvo.GetType().GetField(nome, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return fi == null ? null : fi.GetValue(alvo) as T;
    }

    private static void Restaurar47(MonoBehaviour b)
    {
        if (b == null || b.GetType().Name != "Scooby47SomenteMalhaOriginalNaCamera") return;
        Mesh completo = Campo<Mesh>(b, "malhaCompleta");
        SkinnedMeshRenderer skin = Campo<SkinnedMeshRenderer>(b, "malhaAnimada");
        MeshFilter estatico = Campo<MeshFilter>(b, "malhaEstatica");
        if (completo == null) return;
        if (skin != null)
        { Undo.RecordObject(skin, "51 restaurar mesh original antes do recorte 47"); skin.sharedMesh = completo; }
        else if (estatico != null)
        { Undo.RecordObject(estatico, "51 restaurar mesh original antes do recorte 47"); estatico.sharedMesh = completo; }
    }

    private static MonoBehaviour AcharControlador(Transform raiz)
    {
        if (raiz == null) return null;
        foreach (MonoBehaviour b in raiz.GetComponentsInChildren<MonoBehaviour>(true))
            if (b != null && b.GetType().Name == "ScoobyController") return b;
        return null;
    }

    private static string FazerBackup(Scene cena)
    {
        if (String.IsNullOrEmpty(cena.path) || !File.Exists(cena.path))
            throw new InvalidOperationException("Salve a cena no projeto ANTES de aplicar.");
        const string pasta = "Assets/_SausageRun3D/Backups/Etapa51";
        Directory.CreateDirectory(pasta);
        string destino = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes51.unity");
        File.Copy(cena.path, destino);
        AssetDatabase.ImportAsset(destino);
        return destino;
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying || scooby == null || cameraOlhos == null) return;
        Scene cena = cameraOlhos.gameObject.scene;
        if (!cena.IsValid() || cena != scooby.gameObject.scene)
        { EditorUtility.DisplayDialog("Scooby 51", "Camera e Scooby devem estar na mesma cena.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 51", "Instalar protecao VISUAL?\n" +
            "A cena sera salva e copiada em Backups/Etapa51.\n" +
            "A camera sera bloqueada antes de atravessar paredes, sem mover o jogador.\n" +
            "Os componentes antigos selecionados serao apenas DESATIVADOS.", "FAZER BACKUP E INSTALAR", "Cancelar")) return;
        try
        {
            string backup = FazerBackup(cena);
            Undo.IncrementCurrentGroup();
            int grupo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Scooby51 - camera anti-atravessamento");
            int total = 0;
            if (removerAntigos)
            {
                foreach (MonoBehaviour mb in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || !NomeConflitante(mb.GetType().Name)) continue;
                    Restaurar47(mb);
                    if (mb.enabled)
                    {
                        Undo.RecordObject(mb, "51 desativar interferencia antiga");
                        mb.enabled = false;
                        total++;
                    }
                }
            }
            Scooby51CameraAntiAtravessamento prot = cameraOlhos.GetComponent<Scooby51CameraAntiAtravessamento>();
            if (prot == null) prot = Undo.AddComponent<Scooby51CameraAntiAtravessamento>(cameraOlhos.gameObject);
            Undo.RecordObject(prot, "51 configurar protecao visual");
            prot.raizScooby = scooby;
            prot.controladorMovimento = AcharControlador(scooby);
            prot.protegerGeometriaSemCollider = consultaSemCollider;
            prot.desenharReferencia = mostrarDiagnostico;
            prot.enabled = true;
            EditorUtility.SetDirty(prot);
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            relatorio = "INSTALADO. " + total + " componentes legados desativados; arquivo da cena preservado em " + backup +
                ". Sem alterar controles, colisores, malhas ou materiais. Inicie Play Mode e verifique Console.";
            Debug.Log("[Scooby 51] " + relatorio, prot);
            EditorUtility.DisplayDialog("Scooby 51", relatorio, "OK");
        }
        catch (Exception e)
        {
            relatorio = "ERRO. " + e.Message + ". Inspecione Console/Undo e restaure backup se necessario.";
            Debug.LogException(e);
        }
        Detectar();
    }

    private void Desinstalar()
    {
        if (cameraOlhos == null || EditorApplication.isPlaying) return;
        Scooby51CameraAntiAtravessamento c = cameraOlhos.GetComponent<Scooby51CameraAntiAtravessamento>();
        if (c == null) return;
        if (!EditorUtility.DisplayDialog("Scooby 51", "Remover somente o componente 51?\n" +
            "Isso NAO reativa as correcoes antigas automaticamente. Use o backup para voltar a tudo.", "REMOVER", "Cancelar")) return;
        Undo.DestroyObjectImmediate(c);
        EditorSceneManager.MarkSceneDirty(cameraOlhos.gameObject.scene);
        EditorSceneManager.SaveScene(cameraOlhos.gameObject.scene);
        relatorio = "Removido somente Scooby51CameraAntiAtravessamento. Outros scripts permanecem como estavam.";
    }
}
#endif
