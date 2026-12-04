#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV26;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public sealed class SRInGameUIInstallerV26 : EditorWindow
{
    private string report = "Clique em DIAGNOSTICAR. A ferramenta nao sobrescreve cenas nem scripts existentes.";
    private Vector2 scroll;
    private bool installHud = true;
    private bool hideLegacyDebug = true;
    private bool hideLegacyUGUI = true;

    private const string NewName = "SR_InGameUI_V26";
    private const string OldName = "SR_InGameOptions_V25";
    private const string BackupDir = "Assets/_SausageRun3D/InGameV26/SceneBackups";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/26 - Limpar interface + corrigir volumes e tela cheia")]
    public static void ShowWindow() { GetWindow<SRInGameUIInstallerV26>("InGame UI V26"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | INTERFACE V26", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Atualiza a interface em jogo, ESC, volumes aplicados a fontes reais, tela cheia, HUD e diagnosticos. Preserva Scooby, Maria, AI, animacoes e audio original.", MessageType.Info);
        installHud = EditorGUILayout.ToggleLeft("Criar HUD compacto com energia, biscoitos e missao", installHud);
        hideLegacyDebug = EditorGUILayout.ToggleLeft("Ocultar sinalizadores de debug/ajuda antigos (runtime)", hideLegacyDebug);
        hideLegacyUGUI = EditorGUILayout.ToggleLeft("Ocultar textos antigos sobrepostos (runtime)", hideLegacyUGUI);
        EditorGUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA / AUDIO / HUD", GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR V26", GUILayout.Height(36))) Install();
        if (GUILayout.Button("3 - VALIDAR INSTALACAO", GUILayout.Height(36))) Validate();
        if (GUILayout.Button("4 - REVERTER V26 (REABILITAR MENU V25)", GUILayout.Height(36))) Revert();
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static GameObject GetSceneObjectByName(string name)
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        }
        return null;
    }

    private static string SceneName()
    {
        Scene s = SceneManager.GetActiveScene();
        return s.IsValid() ? s.name : "[sem cena]";
    }

    private static T[] ComponentsInScene<T>() where T : Component
    {
        Scene scene = SceneManager.GetActiveScene();
        var list = new System.Collections.Generic.List<T>();
        foreach (var root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<T>(true));
        return list.ToArray();
    }

    private void Diagnose()
    {
        var audio = ComponentsInScene<AudioSource>();
        var uiTexts = ComponentsInScene<UnityEngine.UI.Text>();
        var eventSystems = ComponentsInScene<EventSystem>();
        int music = 0;
        foreach (var src in audio)
        {
            if (!src) continue;
            string n = ((src.clip ? src.clip.name : "") + " " + src.gameObject.name).ToLowerInvariant();
            if (new[] { "music", "musica", "trilha", "ambient", "chase", "suspense", "persegu", "inspec", "bgm" }.Any(n.Contains)) music++;
        }
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V26 (NAO ALTERA A CENA)");
        sb.AppendLine("Cena: " + SceneName());
        sb.AppendLine("Menu V25: " + (GetSceneObjectByName(OldName) ? "encontrado" : "nao encontrado"));
        sb.AppendLine("V26 instalado: " + (GetSceneObjectByName(NewName) ? "SIM" : "NAO"));
        sb.AppendLine("AudioSources: " + audio.Length + " (musicas por nome/clip: ~" + music + ")");
        sb.AppendLine("Textos UGUI: " + uiTexts.Length);
        sb.AppendLine("EventSystems: " + eventSystems.Length);
        foreach (var es in eventSystems)
        {
            if (!es) continue;
            var legacy = es.GetComponent<StandaloneInputModule>();
            sb.AppendLine("- " + es.name + " | Legacy: " + (legacy && legacy.enabled) +
                          " | InputSystem: " + (es.GetComponent("InputSystemUIInputModule") != null));
        }
        sb.AppendLine("Audio V23 na cena: " + ComponentsInScene<MonoBehaviour>().Count(x => x && x.GetType().Name == "SRMusicDirectorV23"));
        sb.AppendLine();
        sb.AppendLine("NOTA: fontes podem mudar em runtime. O driver V26 descobre novas fontes durante Play.");
        sb.AppendLine("Elementos IMGUI hardcoded precisam de flags visuais no script de origem; a V26 nao desliga componentes gameplay.");
        report = sb.ToString();
        Repaint();
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode antes de instalar.";
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        {
            report = "Abra uma cena jogavel salva (arquivo .unity) antes de instalar.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = Backup(scene);
        if (string.IsNullOrEmpty(backup))
        {
            report = "Nao foi possivel criar backup: instalacao cancelada.";
            return;
        }
        int group = Undo.GetCurrentGroup();
        try
        {
            GameObject old = GetSceneObjectByName(OldName);
            if (old && old.activeSelf)
            {
                Undo.RecordObject(old, "Desabilitar menu anterior V25");
                old.SetActive(false);
            }

            GameObject v26 = GetSceneObjectByName(NewName);
            if (!v26)
            {
                v26 = new GameObject(NewName);
                SceneManager.MoveGameObjectToScene(v26, scene);
                Undo.RegisterCreatedObjectUndo(v26, "Criar UI V26");
            }
            if (!v26.activeSelf)
            {
                Undo.RecordObject(v26, "Ativar UI V26");
                v26.SetActive(true);
            }
            var volume = v26.GetComponent<SRAudioVolumesV26>();
            if (!volume) volume = Undo.AddComponent<SRAudioVolumesV26>(v26);
            var options = v26.GetComponent<SROptionsMenuV26>();
            if (!options) options = Undo.AddComponent<SROptionsMenuV26>(v26);
            Undo.RecordObject(options, "Conectar audio V26");
            options.audioSettings = volume;

            var hud = v26.GetComponent<SRCompactHudV26>();
            if (installHud && !hud) hud = Undo.AddComponent<SRCompactHudV26>(v26);
            if (hud)
            {
                Undo.RecordObject(hud, "Configurar HUD V26");
                hud.enabled = installHud;
                hud.showCompactHud = installHud;
                hud.hideLegacyDebugText = hideLegacyDebug;
                hud.hideLegacyUGUITexts = hideLegacyUGUI;
            }

            int disabledOld = FixEventSystem();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report = "INSTALACAO V26 CONCLUIDA\n" +
                "Cena: " + scene.name + "\n" +
                "Backup: " + backup + "\n" +
                "Menu V25: " + (old ? "desativado" : "nao encontrado") + "\n" +
                "V26: instalado e ativo\n" +
                "StandaloneInputModules legados desativados: " + disabledOld + "\n" +
                "HUD compacto: " + (installHud ? "ATIVO" : "INATIVO") + "\n\n" +
                "Entre em Play, aperte ESC e ajuste Musica/Efeitos.\n" +
                "Teste 0%, 50% e 100% com sons tocando. Em Editor, Tela cheia maximiza Game View; no build, alterna modo janela/tela cheia.";
        }
        catch (Exception ex)
        {
            report = "ERRO: " + ex + "\nRestaure a cena a partir do backup: " + backup;
            Debug.LogException(ex);
        }
        finally
        {
            Undo.CollapseUndoOperations(group);
        }
    }

    private static int FixEventSystem()
    {
        var systems = ComponentsInScene<EventSystem>();
        int count = 0;
        EventSystem selected = null;
        foreach (var es in systems)
            if (es && es.gameObject.activeInHierarchy && es.enabled && !selected) selected = es;
        if (!selected)
        {
            var go = new GameObject("SR_EventSystem_UI_V26");
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(go, "Criar EventSystem V26");
            selected = Undo.AddComponent<EventSystem>(go);
        }
#if ENABLE_INPUT_SYSTEM
        foreach (var es in systems)
            foreach (var legacy in es.GetComponents<StandaloneInputModule>())
                if (legacy && legacy.enabled)
                {
                    Undo.RecordObject(legacy, "Desativar StandaloneInputModule");
                    legacy.enabled = false;
                    count++;
                }
        var module = selected.GetComponent<InputSystemUIInputModule>();
        if (!module) module = Undo.AddComponent<InputSystemUIInputModule>(selected.gameObject);
        if (!module.enabled)
        {
            Undo.RecordObject(module, "Ativar modulo UI novo");
            module.enabled = true;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (!selected.GetComponent<StandaloneInputModule>())
            Undo.AddComponent<StandaloneInputModule>(selected.gameObject);
#endif
        return count;
    }

    private static string Backup(Scene scene)
    {
        if (!File.Exists(scene.path)) return null;
        try
        {
            Directory.CreateDirectory(BackupDir);
            string date = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string dest = BackupDir + "/" + scene.name + "_ANTES_V26_" + date + ".unity";
            int n = 1;
            while (File.Exists(dest)) dest = BackupDir + "/" + scene.name + "_ANTES_V26_" + date + "_" + n++ + ".unity";
            File.Copy(scene.path, dest, false);
            AssetDatabase.Refresh();
            return dest;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            return null;
        }
    }

    private void Validate()
    {
        GameObject old = GetSceneObjectByName(OldName);
        GameObject newer = GetSceneObjectByName(NewName);
        var audio = newer ? newer.GetComponent<SRAudioVolumesV26>() : null;
        var options = newer ? newer.GetComponent<SROptionsMenuV26>() : null;
        var hud = newer ? newer.GetComponent<SRCompactHudV26>() : null;
        report = "VALIDACAO V26\n" +
                 "Cena: " + SceneName() + "\n" +
                 "Menu anterior desativado: " + (!old || !old.activeSelf ? "OK" : "NAO") + "\n" +
                 "V26 ativo: " + (newer && newer.activeInHierarchy ? "OK" : "NAO") + "\n" +
                 "Controle de audio: " + (audio ? "OK" : "FALTA") + "\n" +
                 "Novo menu ESC: " + (options ? "OK" : "FALTA") + "\n" +
                 "HUD compacto: " + (hud ? "OK" : "desabilitado") + "\n" +
                 "InputSystemUIInputModule: " + (ComponentsInScene<EventSystem>().Any(e => e && e.GetComponent("InputSystemUIInputModule") != null) ? "OK" : "AUSENTE") + "\n" +
                 "AUDIO: musica / efeitos e tela cheia devem ser verificados em Play, nao apenas pelo instalador.";
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        string backup = Backup(scene);
        if (string.IsNullOrEmpty(backup))
        {
            report = "Nao foi possivel criar backup; reversao cancelada.";
            return;
        }
        var v26 = GetSceneObjectByName(NewName);
        if (v26) Undo.DestroyObjectImmediate(v26);
        var old = GetSceneObjectByName(OldName);
        if (old && !old.activeSelf)
        {
            Undo.RecordObject(old, "Reativar menu V25");
            old.SetActive(true);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "Objetos UI V26 removidos; menu V25 reativado se existente.\nBackup: " + backup +
                 "\nCaso seja necessario reverter outros componentes de UI, restaure a cena completa do backup ANTES_V26.";
    }
}
#endif
