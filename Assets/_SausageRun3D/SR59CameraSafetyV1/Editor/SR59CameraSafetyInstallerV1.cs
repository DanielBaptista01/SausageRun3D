#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.SR59CameraSafetyV1;

public sealed class SR59CameraSafetyInstallerV1 : EditorWindow
{
    [SerializeField] private Camera cameraScooby;
    [SerializeField] private Transform scoobyRoot;
    [SerializeField] private bool confirmed;
    private string report = "Abra a cena jogavel e clique em DIAGNOSTICAR.";
    private Vector2 scroll;

    private const string PrefKey = "SR59_CameraSafetyV1_PreviousExecutionOrder_";

    [MenuItem("Tools/Sausage Run 3D/Camera/59.1 - Corrigir camera iniciando dentro da superficie")]
    public static void ShowWindow()
    {
        GetWindow<SR59CameraSafetyInstallerV1>("Camera SR59 V1");
    }

    private void OnEnable() { FindRecommendedObjects(); }

    private static bool IsSceneObject(Component component, Scene scene)
    {
        return component && component.gameObject.scene == scene &&
               scene.isLoaded && !EditorUtility.IsPersistent(component);
    }

    private void FindRecommendedObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!cameraScooby || !IsSceneObject(cameraScooby, scene))
        {
            cameraScooby = null;
            Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Camera c in cameras)
                if (IsSceneObject(c, scene) && c.name.IndexOf("CameraScooby", StringComparison.OrdinalIgnoreCase) >= 0)
                { cameraScooby = c; break; }
            if (!cameraScooby)
                foreach (Camera c in cameras)
                    if (IsSceneObject(c, scene) && c.CompareTag("MainCamera"))
                    { cameraScooby = c; break; }
        }
        if (!scoobyRoot || !IsSceneObject(scoobyRoot, scene))
        {
            scoobyRoot = null;
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all)
                if (IsSceneObject(t, scene) && t.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase))
                { scoobyRoot = t; break; }
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | CAMERA SR59 - PRE-FLIGHT", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Trata a lente que comeca dentro de colliders. Nao desativa SR59, SR52, SR53, SR58, nem modifica o jogador. A camera so e reposicionada durante um breve periodo, se for achada uma posicao segura.", MessageType.Info);
        cameraScooby = (Camera)EditorGUILayout.ObjectField("Camera Scooby", cameraScooby, typeof(Camera), true);
        scoobyRoot = (Transform)EditorGUILayout.ObjectField("Raiz do Scooby", scoobyRoot, typeof(Transform), true);
        EditorGUILayout.Space(4);
        if (GUILayout.Button("1 - DIAGNOSTICAR CAMERAS / SR59 / COLISOES", GUILayout.Height(33))) Diagnose();
        confirmed = EditorGUILayout.ToggleLeft("Confirmo que estou na cena JOGAVEL e quero backup antes de instalar", confirmed);
        using (new EditorGUI.DisabledScope(!confirmed))
            if (GUILayout.Button("2 - BACKUP + AJUSTAR ORDEM + INSTALAR PRE-FLIGHT", GUILayout.Height(33))) Install();
        if (GUILayout.Button("3 - VALIDAR PRE-FLIGHT (EDIT / PLAY)", GUILayout.Height(31))) Diagnose();
        if (GUILayout.Button("4 - REMOVER PRE-FLIGHT E RESTAURAR ORDEM", GUILayout.Height(31))) Revert();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static MonoScript GetSR59Script()
    {
        string[] guids = AssetDatabase.FindAssets("SR59BarreiraVisaoExterna t:MonoScript");
        foreach (string guid in guids)
        {
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
            if (script && script.GetClass() != null &&
                script.GetClass().FullName == "SausageRun59.SR59BarreiraVisaoExterna")
                return script;
        }
        return null;
    }

    private static bool HasSR59InScene(Scene scene)
    {
        MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (MonoBehaviour component in all)
        {
            if (!IsSceneObject(component, scene)) continue;
            if (component.GetType().FullName == "SausageRun59.SR59BarreiraVisaoExterna") return true;
        }
        return false;
    }

    private string FindCameraObstructions()
    {
        if (!cameraScooby) return "Camera nao selecionada.";
        // Diagnostico fisico com collider temporario, sem alterar o conteudo da cena.
        GameObject probeObject = new GameObject("SR59_EditorProbe_Temporario");
        probeObject.hideFlags = HideFlags.HideAndDontSave;
        var probe = probeObject.AddComponent<SphereCollider>();
        probe.radius = 0.065f;
        probe.isTrigger = true;
        probe.enabled = false;
        StringBuilder sb = new StringBuilder();
        try
        {
            Physics.SyncTransforms();
            Vector3 center = cameraScooby.transform.position;
            Collider[] near = Physics.OverlapSphere(center, 0.065f, ~0,
                                                      QueryTriggerInteraction.Ignore);
            int overlaps = 0;
            foreach (Collider col in near)
            {
                if (!col || col.isTrigger || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                if (col.transform.IsChildOf(cameraScooby.transform)) continue;
                if (scoobyRoot && col.transform.IsChildOf(scoobyRoot)) continue;
                Vector3 direction;
                float penetration;
                if (Physics.ComputePenetration(probe, center, Quaternion.identity,
                                               col, col.transform.position,
                                               col.transform.rotation, out direction, out penetration) &&
                    penetration > 0.0001f)
                {
                    overlaps++;
                    sb.AppendLine("  COLISAO: " + col.name + " / " + col.GetType().Name +
                                  " | profundidade " + penetration.ToString("F3") + "m");
                }
            }
            if (overlaps == 0)
                sb.AppendLine("  Nenhuma intersecao detectada em colliders fisicos na lente.");
            else
                sb.AppendLine("  Intersecoes na lente: " + overlaps);
            sb.AppendLine("  NOTA: superficies feitas apenas de MeshRenderer sem Collider nao sao verificadas aqui.");
        }
        finally
        {
            DestroyImmediate(probeObject);
        }
        return sb.ToString();
    }

    private void Diagnose()
    {
        FindRecommendedObjects();
        Scene scene = SceneManager.GetActiveScene();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO SR59 V1 (NAO ALTERA A CENA)");
        sb.AppendLine("Cena ativa: " + scene.name);
        sb.AppendLine("SR59 na cena: " + (HasSR59InScene(scene) ? "SIM" : "NAO"));
        MonoScript script = GetSR59Script();
        if (script)
        {
            sb.AppendLine("SR59 script: " + AssetDatabase.GetAssetPath(script));
            sb.AppendLine("Ordem de LateUpdate SR59: " + MonoImporter.GetExecutionOrder(script));
        }
        else
            sb.AppendLine("ATENCAO: arquivo SR59BarreiraVisaoExterna.cs nao foi localizado/compilado.");
        if (cameraScooby)
        {
            sb.AppendLine("Camera: " + cameraScooby.name + " / " + cameraScooby.gameObject.scene.name);
            sb.AppendLine("Posicao mundial: " + cameraScooby.transform.position.ToString("F3"));
            sb.AppendLine("Near clip: " + cameraScooby.nearClipPlane.ToString("F3") + "m (nao alterado)");
            if (scoobyRoot)
            {
                sb.AppendLine("Scooby: " + scoobyRoot.name);
                sb.AppendLine("Distancia camera / raiz Scooby: " +
                              Vector3.Distance(cameraScooby.transform.position,
                                               scoobyRoot.position).ToString("F3") + "m");
            }
            var guard = cameraScooby.GetComponent<SR59LensPreflightV1>();
            sb.AppendLine("Pre-flight instalado: " + (guard ? "SIM" : "NAO"));
            if (guard)
            {
                sb.AppendLine("Pre-flight ativo: " + guard.isActiveAndEnabled);
                if (EditorApplication.isPlaying)
                {
                    sb.AppendLine("Correcoes aplicadas: " + guard.correctionsApplied);
                    sb.AppendLine("Obstrucao detectada: " + guard.lastPositionHadObstruction);
                    sb.AppendLine("Falha em encontrar posicao segura: " + guard.lastCorrectionFailed);
                    sb.AppendLine("Ultimo collider: " + (guard.lastObstructionName ?? "nenhum"));
                }
            }
            sb.Append(FindCameraObstructions());
        }
        else sb.AppendLine("CAMERA: nao encontrada. Arraste CameraScooby para o campo acima.");
        sb.AppendLine("O erro do Console indica falha de reconhecimento do lado EXTERNO da superficie.");
        sb.AppendLine("Se a lente nao sobrepoe nenhum Collider, a causa pode estar no algoritmo interno SR59 ou em um MeshRenderer sem Collider. Nesse caso, abra SR59BarreiraVisaoExterna.cs linhas 380-510.");
        report = sb.ToString();
        Repaint();
    }

    private static string BackupActiveScene(Scene scene)
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "SR59_Backups"));
        Directory.CreateDirectory(dir);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string baseName = Path.GetFileNameWithoutExtension(scene.path);
        string dest = Path.Combine(dir, baseName + "_ANTES_SR59_V1_" + stamp + ".unity");
        int suffix = 0;
        while (File.Exists(dest)) dest = Path.Combine(dir, baseName + "_ANTES_SR59_V1_" + stamp + "_" + (++suffix) + ".unity");
        File.Copy(Path.GetFullPath(scene.path), dest, false);
        return dest;
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de instalar."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        { report = "Salve e abra a cena jogavel primeiro."; return; }
        FindRecommendedObjects();
        if (!cameraScooby || !IsSceneObject(cameraScooby, scene))
        { report = "Selecione a CameraScooby da cena ativa."; return; }
        MonoScript script = GetSR59Script();
        if (!script || !HasSR59InScene(scene))
        { report = "SR59 nao encontrado na cena ou o arquivo original nao compila. Nenhuma mudanca realizada."; return; }
        if (cameraScooby.GetComponent<SR59LensPreflightV1>())
        { report = "O pre-flight ja esta instalado nesta camera; use VALIDAR."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup;
        try { backup = BackupActiveScene(scene); }
        catch (Exception e) { report = "FALHA AO FAZER BACKUP: " + e.Message; return; }
        try
        {
            var guard = Undo.AddComponent<SR59LensPreflightV1>(cameraScooby.gameObject);
            guard.scoobyRoot = scoobyRoot;
            guard.lensRadius = 0.065f;
            guard.maximumCorrection = 0.24f;
            guard.surfaceClearance = 0.025f;
            guard.startupWindowSeconds = 1.5f;
            EditorUtility.SetDirty(guard);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            string key = PrefKey + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script));
            if (!EditorPrefs.HasKey(key))
                EditorPrefs.SetInt(key, MonoImporter.GetExecutionOrder(script));
            // Executar SR59 DEPOIS dos demais ajustes de camera e do pre-flight (30000).
            // A ordem 31000 fica registrada e reversivel pelo botao 4.
            MonoImporter.SetExecutionOrder(script, 31000);
            report = "INSTALADO SR59 V1 (recarregamento de scripts pode ocorrer)\n" +
                     "Backup: " + backup + "\n" +
                     "Camera: " + cameraScooby.name + "\n" +
                     "SR59 LateUpdate: ordem 31000, depois do pre-flight (30000).\n" +
                     "Proximo passo: Play > VALIDAR. Se persistir, examine o SR59 original.";
        }
        catch (Exception e)
        {
            report = "Falha depois do backup (" + backup + "): " + e +
                     "\nA cena pode ser restaurada manualmente a partir do backup.";
            Debug.LogException(e);
        }
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de reverter."; return; }
        if (!EditorUtility.DisplayDialog("Reverter SR59 V1?",
               "Remove somente o componente de pre-flight e restaura a ordem SR59 guardada antes da instalacao. O backup da cena sera mantido.",
               "Reverter", "Cancelar")) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        int removed = 0;
        if (cameraScooby)
        {
            var guard = cameraScooby.GetComponent<SR59LensPreflightV1>();
            if (guard) { Undo.DestroyObjectImmediate(guard); removed++; }
        }
        if (removed > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        MonoScript script = GetSR59Script();
        string oldOrder = "nao registrado";
        if (script)
        {
            string key = PrefKey + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script));
            if (EditorPrefs.HasKey(key))
            {
                int order = EditorPrefs.GetInt(key);
                oldOrder = order.ToString();
                MonoImporter.SetExecutionOrder(script, order);
                EditorPrefs.DeleteKey(key);
            }
        }
        report = "REVERSAO CONCLUIDA. Componentes removidos: " + removed +
                 ". Ordem SR59 anterior: " + oldOrder + ".\n" +
                 "Backups originais permanecem em SR59_Backups/ na raiz do projeto.";
    }
}
#endif
