#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class SRInputSystemAuditV253 : EditorWindow
{
    private Vector2 scroll;
    private string report = "Clique em 1 - DIAGNOSTICAR para verificar os modulos de entrada sem alterar a cena.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/25.3 - Corrigir Input System (ESC + G + UI)")]
    public static void OpenWindow()
    {
        GetWindow<SRInputSystemAuditV253>("Input V25.3");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | INPUT SYSTEM V25.3", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Corrige GetKeyDown e o modulo UI legado da V25 sem mudar Player Settings, sem tocar na MariaAI ou nos controles do Scooby.", MessageType.Info);
        EditorGUILayout.Space(5);
        if (GUILayout.Button("1 - DIAGNOSTICAR MODULOS E SCRIPTS", GUILayout.Height(32))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + CORRIGIR EVENTSYSTEM DA CENA", GUILayout.Height(32))) FixEventSystem();
        if (GUILayout.Button("3 - VALIDAR MODULOS", GUILayout.Height(32))) Diagnose();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static bool IsSceneObject(EventSystem es)
    {
        return es && es.gameObject.scene.IsValid() && es.gameObject.scene.isLoaded &&
               !EditorUtility.IsPersistent(es);
    }

    private static List<EventSystem> CurrentSceneSystems()
    {
        Scene current = SceneManager.GetActiveScene();
        var all = Resources.FindObjectsOfTypeAll<EventSystem>();
        List<EventSystem> result = new List<EventSystem>();
        foreach (var es in all)
        {
            if (IsSceneObject(es) && es.gameObject.scene == current)
                result.Add(es);
        }
        return result;
    }

    private void Diagnose()
    {
        Scene scene = SceneManager.GetActiveScene();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO INPUT V25.3 (SEM ALTERAR A CENA)");
        sb.AppendLine("Cena ativa: " + scene.name);
#if ENABLE_INPUT_SYSTEM
        sb.AppendLine("ENABLE_INPUT_SYSTEM: SIM");
#else
        sb.AppendLine("ENABLE_INPUT_SYSTEM: NAO");
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        sb.AppendLine("ENABLE_LEGACY_INPUT_MANAGER: SIM");
#else
        sb.AppendLine("ENABLE_LEGACY_INPUT_MANAGER: NAO");
#endif

        var systems = CurrentSceneSystems();
        sb.AppendLine("EventSystems na cena: " + systems.Count);
        foreach (var es in systems)
        {
            sb.AppendLine("- " + es.name + " | ativo: " + es.isActiveAndEnabled);
            var mods = es.GetComponents<BaseInputModule>();
            foreach (var mod in mods)
            {
                if (!mod) continue;
                sb.AppendLine("  - " + mod.GetType().Name + " | habilitado: " + mod.enabled);
            }
        }
        if (systems.Count == 0)
            sb.AppendLine("  (o menu V25.3 cria o EventSystem moderno em runtime quando necessario)");

        sb.AppendLine();
        sb.AppendLine("Scripts V25 presentes:");
        string root = "Assets/_SausageRun3D/InGameV25/Scripts/";
        string[] required = { "SRInGameOptionsMenuV25.cs", "SRDoghouseBowlInteractV25.cs", "SRInputCompatV253.cs" };
        foreach (string file in required)
        {
            string path = root + file;
            sb.AppendLine("- " + file + ": " + (File.Exists(path) ? "OK" : "FALTA"));
        }

        sb.AppendLine();
        sb.AppendLine("ATENCAO: outros scripts mais antigos podem conter chamadas UnityEngine.Input.");
        sb.AppendLine("Os arquivos V25.3 corrigem somente o menu ESC, os potes G e o EventSystem da interface.");
        sb.AppendLine("Se restarem erros, abra o primeiro erro e confira a pilha de chamadas para identificar o outro script.");
        report = sb.ToString();
        Repaint();
    }

    private void FixEventSystem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode antes de modificar o EventSystem da cena.";
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            report = "A cena ativa nao e valida.";
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BackupScene(scene);
        var systems = CurrentSceneSystems();
        int disabledLegacy = 0;
        int createdModern = 0;
        int createdEvents = 0;

        EventSystem main = null;
        foreach (var es in systems)
        {
            if (es && es.isActiveAndEnabled)
            {
                main = es;
                break;
            }
        }
        // Um EventSystem desativado nao processa eventos; precisamos de um ativo.
        if (!main)
        {
            GameObject go = new GameObject("SR_EventSystem_InputSystem_V253");
            Undo.RegisterCreatedObjectUndo(go, "Create Input System EventSystem");
            SceneManager.MoveGameObjectToScene(go, scene);
            main = Undo.AddComponent<EventSystem>(go);
            createdEvents++;
            systems.Add(main);
        }

#if ENABLE_INPUT_SYSTEM
        foreach (var es in systems)
        {
            if (!es) continue;
            foreach (var legacy in es.GetComponents<StandaloneInputModule>())
            {
                if (!legacy.enabled) continue;
                Undo.RecordObject(legacy, "Disable Standalone Input Module");
                legacy.enabled = false;
                disabledLegacy++;
            }
        }
        var module = main.GetComponent<InputSystemUIInputModule>();
        if (!module)
        {
            module = Undo.AddComponent<InputSystemUIInputModule>(main.gameObject);
            createdModern++;
        }
        if (!module.enabled)
        {
            Undo.RecordObject(module, "Enable Input System UI Module");
            module.enabled = true;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (!main.GetComponent<StandaloneInputModule>())
        {
            Undo.AddComponent<StandaloneInputModule>(main.gameObject);
            createdModern++;
        }
#endif
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();
        report = "REPARO INPUT V25.3 CONCLUIDO\n" +
                 "Cena: " + scene.name + "\n" +
                 "EventSystem(s) criados: " + createdEvents + "\n" +
                 "Modulos StandaloneInputModule desativados: " + disabledLegacy + "\n" +
                 "Modulos UI compativeis adicionados: " + createdModern + "\n" +
                 "Backup criado em Assets/_SausageRun3D/InGameV25/SceneBackups\n\n" +
                 "Recomendado: reinicie o Play e teste ESC, botoes do menu, G perto dos potes e movimentacao do Scooby.";
    }

    private static void BackupScene(Scene scene)
    {
        if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path)) return;
        string dir = "Assets/_SausageRun3D/InGameV25/SceneBackups";
        Directory.CreateDirectory(dir);
        string name = Path.GetFileNameWithoutExtension(scene.path);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string dest = Path.Combine(dir, name + "_ANTES_INPUT_V253_" + stamp + ".unity");
        int index = 0;
        while (File.Exists(dest))
        {
            index++;
            dest = Path.Combine(dir, name + "_ANTES_INPUT_V253_" + stamp + "_" + index + ".unity");
        }
        File.Copy(scene.path, dest);
    }
}
#endif
