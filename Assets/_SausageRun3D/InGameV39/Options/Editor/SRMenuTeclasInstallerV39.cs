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

/// <summary>Instalacao idempotente V39: adiciona o controlador somente se estiver ausente.</summary>
public sealed class SRMenuTeclasInstallerV39 : EditorWindow
{
    private const string BackupDirectory = "Assets/_SausageRun3D/InGameV39/Options/SceneBackups";
    private SRResponsiveOptionsV36 controller;
    private string report = "Abra a cena jogavel. Execute DIAGNOSTICAR antes de instalar.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/39 - Botao TECLAS e guia de mecanicas")]
    private static void Open() { GetWindow<SRMenuTeclasInstallerV39>("Menu Teclas V39"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | MENU TECLAS V39", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Insere TECLAS abaixo de CONTINUAR no menu V37 existente; ao clicar, abre um guia com " +
            "comandos e mecanicas, rolagem e VOLTAR. Nao cria um segundo menu nem altera as teclas de gameplay.",
            MessageType.Info);
        controller = (SRResponsiveOptionsV36)EditorGUILayout.ObjectField(
            "Menu atual (V36/V37/V39)", controller, typeof(SRResponsiveOptionsV36), true);
        if (controller && !EditorApplication.isPlaying)
        {
            EditorGUI.BeginChangeCheck();
            string runLabel = EditorGUILayout.TextField("Correr (texto no tutorial)", controller.sprintKeyLabel);
            string biteLabel = EditorGUILayout.TextField("Morder (texto no tutorial)", controller.biteKeyLabel);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(controller, "Atualizar rotulos do tutorial V39");
                controller.sprintKeyLabel = runLabel;
                controller.biteKeyLabel = biteLabel;
                EditorUtility.SetDirty(controller);
            }
        }
        GUILayout.Space(7);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA E MENU", GUILayout.Height(37))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + GARANTIR MENU V39", GUILayout.Height(43))) Install();
        if (GUILayout.Button("3 - VALIDAR TECLAS DURANTE PLAY", GUILayout.Height(37))) Validate();
        EditorGUILayout.HelpBox(
            "Se V37 ja esta instalado, basta substituir o SRResponsiveOptionsV36.cs do ZIP: " +
            "o botao TECLAS e a pagina de ajuda aparecerao automaticamente. " +
            "A etapa 2 so e necessaria caso falte o controlador na cena.", MessageType.None);
        GUILayout.Space(6);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<Transform> ActiveSceneTransforms()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t;
    }

    private SRResponsiveOptionsV36 FindController()
    {
        foreach (Transform t in ActiveSceneTransforms())
        {
            var found = t.GetComponent<SRResponsiveOptionsV36>();
            if (found) return found;
        }
        if (Application.isPlaying)
            foreach (var found in Resources.FindObjectsOfTypeAll<SRResponsiveOptionsV36>())
                if (found && found.gameObject.scene.IsValid()) return found;
        return null;
    }

    private void Diagnose()
    {
        if (!controller) controller = FindController();
        Scene scene = SceneManager.GetActiveScene();
        int originals = 0;
        foreach (Transform t in ActiveSceneTransforms())
        {
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
            {
                if (!mb) continue;
                string name = mb.GetType().Name;
                if (name == "SRInGameOptionsMenuV25" || name == "SROptionsMenuV26") originals++;
            }
        }
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V39 | Cena: " + scene.name);
        sb.AppendLine("Cena salva: " + (!string.IsNullOrEmpty(scene.path)));
        sb.AppendLine("Menu original V25/V26 encontrado (componentes): " + originals);
        sb.AppendLine("Controlador responsivo V36: " + (controller ? controller.name : "AUSENTE"));
        if (Application.isPlaying && controller)
        {
            sb.AppendLine("Menu reconhecido: " + controller.menuFound);
            sb.AppendLine("Opcoes visiveis: " + controller.menuVisible);
            sb.AppendLine("Ajuda TECLAS visivel: " + controller.keysHelpVisible);
            sb.AppendLine("Status: " + controller.currentStatus);
        }
        else sb.AppendLine("Em Edit Mode: a pagina e criada ao entrar em Play.");
        report = sb.ToString();
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(BackupDirectory);
        string stem = BackupDirectory + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_V39_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string candidate = stem + ".unity";
        int counter = 1;
        while (File.Exists(candidate)) candidate = stem + "_" + (counter++) + ".unity";
        File.Copy(scene.path, candidate);
        AssetDatabase.ImportAsset(candidate);
        return candidate;
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        {
            report = "Pare Play Mode e abra uma cena jogavel ja salva antes de instalar.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!controller) controller = FindController();
        if (controller)
        {
            report = "O controlador existente ja recebe o novo botao TECLAS pelo script V39. " +
                "Nenhuma modificacao na cena foi necessaria. Entre em Play e teste.";
            return;
        }
        string backup = Backup(scene);
        GameObject go = new GameObject("SR_OptionsPersistent_V36");
        Undo.RegisterCreatedObjectUndo(go, "Instalar menu de teclas V39");
        SceneManager.MoveGameObjectToScene(go, scene);
        controller = Undo.AddComponent<SRResponsiveOptionsV36>(go);
        controller.enableResponsiveOverlay = true;
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "Controlador V39 instalado sem duplicatas. Backup: " + backup +
            "\nAbra o menu com ESC, clique TECLAS, role as secoes e use VOLTAR.";
    }

    private void Validate()
    {
        if (!EditorApplication.isPlaying)
        {
            report = "Entre em Play, abra OPCOES com ESC e clique TECLAS antes de validar.";
            return;
        }
        Diagnose();
        report += "\nTESTE MANUAL: CONTINUAR, TECLAS, VOLTAR, REINICIAR FASE, SAIR; " +
            "navegue ate a ultima secao e teste rolagem. " +
            "Apos reiniciar, ESC deve abrir o menu atualizado novamente, sem duplicacao.";
    }
}
#endif
