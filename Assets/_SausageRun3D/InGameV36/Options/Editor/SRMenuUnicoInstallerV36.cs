#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV36;

public sealed class SRMenuUnicoInstallerV36 : EditorWindow
{
    private const string BackupDir = "Assets/_SausageRun3D/InGameV36/Options/SceneBackups";
    private SRResponsiveOptionsV36 controller;
    private Vector2 scroll;
    private string report = "Abra e SALVE a cena jogável, depois clique em Diagnosticar.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/36 - Corrigir menu antigo apos reinicio")]
    private static void Open() { GetWindow<SRMenuUnicoInstallerV36>("Menu único V36"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | MENU ÚNICO V36", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Evita que o menu de opções antigo reapareça após REINICIAR FASE. O novo menu fica persistente entre cargas de cena. " +
            "Os scripts originais de opções/áudio NÃO são excluídos: seus gráficos são escondidos; os eventos continuam funcionando.",
            MessageType.Info);
        controller = (SRResponsiveOptionsV36)EditorGUILayout.ObjectField(
            "Menu visual V36", controller, typeof(SRResponsiveOptionsV36), true);
        GUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR MENUS E SCENE", GUILayout.Height(38))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + REMOVER ADAPTADORES ANTIGOS + INSTALAR V36", GUILayout.Height(43))) Install();
        if (GUILayout.Button("3 - VALIDAR REINICIO EM PLAY", GUILayout.Height(36))) Validate();
        EditorGUILayout.HelpBox("A correção V36 é carregada automaticamente em Play após importar os scripts. " +
            "Execute o botão 2 para remover de forma permanente os adaptadores V34/V35 desta cena e salvar backup. " +
            "O V36 também desativa visualmente versões antigas em outras cenas durante Play.", MessageType.Warning);
        GUILayout.Space(6);
        EditorGUILayout.LabelField("RELATÓRIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }

    private static List<MonoBehaviour> LegacyVisualAdapters()
    {
        var list = new List<MonoBehaviour>();
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                if (mb && (mb.GetType().Name == "SRResponsiveOptionsV34" || mb.GetType().Name == "SRResponsiveOptionsV35"))
                    list.Add(mb);
        return list;
    }

    private SRResponsiveOptionsV36 FindController()
    {
        foreach (GameObject go in SceneObjects())
        {
            SRResponsiveOptionsV36 found = go.GetComponent<SRResponsiveOptionsV36>();
            if (found) return found;
        }
        if (Application.isPlaying)
            foreach (SRResponsiveOptionsV36 found in Resources.FindObjectsOfTypeAll<SRResponsiveOptionsV36>())
                if (found && found.gameObject.scene.IsValid()) return found;
        return null;
    }

    private static string BackupScene(Scene scene)
    {
        Directory.CreateDirectory(BackupDir);
        string root = BackupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_V36_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = root + ".unity";
        int suffix = 1;
        while (File.Exists(path)) path = root + "_" + (suffix++) + ".unity";
        File.Copy(scene.path, path);
        AssetDatabase.ImportAsset(path);
        return path;
    }

    private void Diagnose()
    {
        if (!controller) controller = FindController();
        var old = LegacyVisualAdapters();
        var sb = new StringBuilder();
        Scene scene = SceneManager.GetActiveScene();
        sb.AppendLine("MENU V36 | CENA: " + scene.name);
        sb.AppendLine("Cena salva: " + (!string.IsNullOrEmpty(scene.path)));
        sb.AppendLine("Adaptadores antigos V34/V35: " + old.Count);
        foreach (MonoBehaviour mb in old)
            sb.AppendLine(" - " + mb.GetType().Name + " no objeto: " + mb.name);
        sb.AppendLine("Adaptador V36: " + (controller ? controller.name : "Ainda não adicionado na cena"));
        if (Application.isPlaying && controller)
        {
            sb.AppendLine("Menu original encontrado: " + controller.menuFound);
            sb.AppendLine("Menu opções visível: " + controller.menuVisible);
            sb.AppendLine("Status: " + controller.currentStatus);
            sb.AppendLine("Sliders: " + controller.originalSliderCount + " | Botões: " + controller.originalButtonCount);
        }
        sb.AppendLine("Fonte funcional do menu: V25/V26 NÃO será excluída.");
        sb.AppendLine("O V36 usa DontDestroyOnLoad e se reconecta aos controles após nova cena.");
        report = sb.ToString();
        Repaint();
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        {
            report = "PARE o Play, abra uma cena JOGÁVEL e salve a cena antes de instalar.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = BackupScene(scene);
        List<MonoBehaviour> old = LegacyVisualAdapters();
        int removed = 0;
        foreach (MonoBehaviour mb in old)
        {
            if (!mb) continue;
            if (mb.transform.parent == null && mb.transform.childCount == 0 &&
                (mb.gameObject.name == "SR_ResponsiveOptionsLayout_V34" ||
                 mb.gameObject.name == "SR_ResponsiveOptionsLayout_V35"))
                Undo.DestroyObjectImmediate(mb.gameObject);
            else
                Undo.DestroyObjectImmediate(mb);
            removed++;
        }
        if (!controller) controller = FindController();
        if (!controller)
        {
            GameObject go = new GameObject("SR_OptionsPersistent_V36");
            Undo.RegisterCreatedObjectUndo(go, "Instalar menu único V36");
            SceneManager.MoveGameObjectToScene(go, scene);
            controller = Undo.AddComponent<SRResponsiveOptionsV36>(go);
        }
        Undo.RecordObject(controller, "Configurar menu único V36");
        controller.enableResponsiveOverlay = true;
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "INSTALAÇÃO V36 CONCLUÍDA\nCena: " + scene.name +
            "\nBackup: " + backup +
            "\nAdaptadores antigos removidos: " + removed +
            "\nV36: " + controller.name +
            "\nPreservados: V25/V26, callbacks de volume, tela cheia, continuar e reiniciar.\n" +
            "\nPRÓXIMO TESTE: Play > ESC > Reiniciar Fase > ESC.\n" +
            "Esperado: só o menu V36, sem 'Fontes detectadas' e sem painel antigo.";
    }

    private void Validate()
    {
        if (!EditorApplication.isPlaying)
        {
            report = "Teste em Play. Abra opções (ESC), clique REINICIAR FASE e abra opções novamente; depois execute este diagnóstico.";
            return;
        }
        Diagnose();
        report += "\nVerificação manual indispensável: MENU NÃO VISÍVEL ao reiniciar; menu atual ABRE com ESC; " +
                  "sem duplicação nem 'Fontes detectadas'; volumes, tela cheia, continuar, reiniciar e sair ainda operacionais.";
    }
}
#endif
