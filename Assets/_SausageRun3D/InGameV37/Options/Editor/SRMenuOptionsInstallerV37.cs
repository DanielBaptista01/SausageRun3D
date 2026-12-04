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

public sealed class SRMenuOptionsInstallerV37 : EditorWindow
{
    private const string BackupDir = "Assets/_SausageRun3D/InGameV37/Options/SceneBackups";
    private SRResponsiveOptionsV36 controller;
    private Vector2 scroll;
    private string report = "Abra e SALVE a cena jogável, depois clique em Diagnosticar.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/37 - Primeira abertura + alinhamento de opcoes")]
    private static void Open() { GetWindow<SRMenuOptionsInstallerV37>("Menu opções V37"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | OPÇÕES V37", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Corrige a PRIMEIRA abertura depois de iniciar/reiniciar: conecta a UI com o painel original INATIVO " +
            "e impede um frame do menu antigo. Organiza Volume geral / Música / Efeitos / Tela cheia " +
            "na mesma grade horizontal. Mantém os callbacks originais de áudio e pausa.",
            MessageType.Info);
        controller = (SRResponsiveOptionsV36)EditorGUILayout.ObjectField(
            "Menu visual V37 (usa SRResponsiveOptionsV36)", controller, typeof(SRResponsiveOptionsV36), true);
        GUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR MENUS E SCENE", GUILayout.Height(38))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR CORREÇÃO V37", GUILayout.Height(43))) Install();
        if (GUILayout.Button("3 - VALIDAR PRIMEIRO ESC / REINÍCIO", GUILayout.Height(36))) Validate();
        EditorGUILayout.HelpBox("Esta V37 ATUALIZA o mesmo arquivo e a mesma classe SRResponsiveOptionsV36 (preservar o .meta existente). " +
            "Instale também na CENA JOGÁVEL para não depender apenas do bootstrap. " +
            "O menu antigo permanece como fonte dos eventos mas seus Graphics ficam invisíveis antes do primeiro ESC.", MessageType.Warning);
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
            "_ANTES_V37_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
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
        sb.AppendLine("MENU V37 | CENA: " + scene.name);
        sb.AppendLine("Cena salva: " + (!string.IsNullOrEmpty(scene.path)));
        sb.AppendLine("Adaptadores antigos V34/V35: " + old.Count);
        foreach (MonoBehaviour mb in old)
            sb.AppendLine(" - " + mb.GetType().Name + " no objeto: " + mb.name);
        sb.AppendLine("Adaptador V37/V36: " + (controller ? controller.name : "Ainda não adicionado na cena"));
        if (Application.isPlaying && controller)
        {
            sb.AppendLine("Menu original encontrado: " + controller.menuFound);
            sb.AppendLine("Menu opções visível: " + controller.menuVisible);
            sb.AppendLine("Status: " + controller.currentStatus);
            sb.AppendLine("Sliders: " + controller.originalSliderCount + " | Botões: " + controller.originalButtonCount);
        }
        sb.AppendLine("Fonte funcional do menu: V25/V26 NÃO será excluída.");
        sb.AppendLine("O V37 usa binding antecipado em menu inativo e DontDestroyOnLoad do V36.");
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
            Undo.RegisterCreatedObjectUndo(go, "Instalar menu opções V37");
            SceneManager.MoveGameObjectToScene(go, scene);
            controller = Undo.AddComponent<SRResponsiveOptionsV36>(go);
        }
        Undo.RecordObject(controller, "Configurar menu opções V37");
        controller.enableResponsiveOverlay = true;
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "INSTALAÇÃO V37 CONCLUÍDA\nCena: " + scene.name +
            "\nBackup: " + backup +
            "\nAdaptadores antigos removidos: " + removed +
            "\nAdaptador de layout V37: " + controller.name +
            "\nPreservados: V25/V26, callbacks de volume, tela cheia, continuar e reiniciar.\n" +
            "\nPRÓXIMO TESTE: Play > PRIMEIRO ESC > Continuar > ESC > Reiniciar Fase > ESC.\n" +
            "Esperado: apenas o menu novo desde a primeira abertura; Volume/Música/Efeitos/Tela cheia alinhados.";
    }

    private void Validate()
    {
        if (!EditorApplication.isPlaying)
        {
            report = "Teste em Play. Valide ANTES do primeiro ESC, abra opções, reinicie e abra novamente.";
            return;
        }
        Diagnose();
        report += "\nTESTES V37: observe a PRIMEIRA abertura após Play e após Reiniciar Fase; " +
                  "o menu antigo nunca deve aparecer, nem por um frame; " +
                  "Volume geral, Música, Efeitos e Tela cheia devem ter o mesmo alinhamento à esquerda; " +
                  "teste sliders, tela cheia, continuar, reiniciar e sair.";
    }
}
#endif
