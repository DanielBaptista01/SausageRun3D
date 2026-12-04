#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV27;

public sealed class SRHUDInstallerV27 : EditorWindow
{
    private const string HudRoot = "SR_InGameHUD_V27";
    private const string BackupFolder = "Assets/_SausageRun3D/InGameV27/SceneBackups";
    private string report = "Abra a cena JOGAVEL em Edit Mode, depois clique em DIAGNOSTICAR.";
    private Vector2 scroll;
    private bool installKnownPrompts = true;
    private bool hideOldHud = true;
    private bool showConsoleWarnings = false;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27 - HUD de coracoes + interacoes sem OnGUI")]
    public static void Open()
    {
        GetWindow<SRHUDInstallerV27>("HUD V27");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD V27", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("HUD de coracoes, objetivos, prompts e notificacoes em Canvas. Preserva gameplay, musica, MariaAI e fisica.\nScripts OnGUI sao auditados e migrados separadamente, com backup.", MessageType.Info);
        hideOldHud = EditorGUILayout.ToggleLeft("Desativar HUD V26/V26.1 anterior (somente componente visual)", hideOldHud);
        installKnownPrompts = EditorGUILayout.ToggleLeft("Conectar potes e interacoes conhecidas (apenas prompt visual)", installKnownPrompts);
        showConsoleWarnings = EditorGUILayout.ToggleLeft("Mostrar avisos detalhados no Console", showConsoleWarnings);
        EditorGUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR A CENA", GUILayout.Height(35))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR HUD V27", GUILayout.Height(35))) Install();
        if (GUILayout.Button("3 - VALIDAR HUD E PROMPTS", GUILayout.Height(35))) Validate();
        if (GUILayout.Button("4 - REVERTER OBJETOS HUD V27", GUILayout.Height(35))) Revert();
        EditorGUILayout.HelpBox("Para eliminar os OnGUI restantes, use: Tools > Sausage Run 3D > Gameplay > 27.1 - Auditar e migrar paineis OnGUI", MessageType.None);
        EditorGUILayout.Space(10);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        var current = SceneManager.GetActiveScene();
        foreach (var root in current.GetRootGameObjects())
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                yield return transform.gameObject;
        }
    }

    private static GameObject Find(string name)
    {
        return SceneObjects().FirstOrDefault(go => go && go.name == name);
    }

    private static string Backup(Scene scene)
    {
        if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path)) return null;
        Directory.CreateDirectory(BackupFolder);
        string dest = BackupFolder + "/" + scene.name + "_ANTES_HUD_V27_" +
                      DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
        File.Copy(scene.path, dest, false);
        AssetDatabase.Refresh();
        return dest;
    }

    private static List<MonoBehaviour> FindOldHudVisuals()
    {
        var output = new List<MonoBehaviour>();
        foreach (GameObject item in SceneObjects())
            foreach (var mono in item.GetComponents<MonoBehaviour>())
                if (mono && (mono.GetType().Name == "SRCompactHudV26" ||
                             mono.GetType().Name == "SRInGameHUDController" ||
                             mono.GetType().Name == "SRHUDV26")) output.Add(mono);
        return output;
    }

    private void Diagnose()
    {
        Scene scene = SceneManager.GetActiveScene();
        var all = SceneObjects().ToList();
        var old = FindOldHudVisuals();
        var prompt = all.SelectMany(o => o.GetComponents<SRHUDPromptSourceV27>()).Count();
        report = "DIAGNOSTICO V27 (SEM MODIFICACOES)\n" +
                 "Cena: " + scene.name + "\n" +
                 "Cena salva: " + (!string.IsNullOrEmpty(scene.path) ? "SIM" : "NAO") + "\n" +
                 "Scooby: " + (all.Any(o => o.name == "Scooby") ? "ENCONTRADO" : "NAO ENCONTRADO") + "\n" +
                 "HUD V27 instalado: " + (Find(HudRoot) ? "SIM" : "NAO") + "\n" +
                 "HUDs antigos V26/V26.1: " + old.Count + "\n" +
                 "Prompts visuais V27: " + prompt + "\n" +
                 "Bowl station V25: " + (all.Any(o => o.name == "SR_DogBowlStation_V25") ? "SIM" : "NAO") + "\n\n" +
                 "OBS: a ferramenta OnGUI V27.1 analisa os scripts fonte sem alterar logica de jogo.";
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "PARE o Play Mode."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            report = "Abra a cena jogavel SALVA no Editor antes de instalar.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup;
        try { backup = Backup(scene); }
        catch (Exception e) { report = "Backup falhou. Nada foi alterado. " + e.Message; return; }
        if (string.IsNullOrEmpty(backup)) { report = "Backup nao criado. Instalacao cancelada."; return; }

        int undoGroup = Undo.GetCurrentGroup();
        try
        {
            GameObject root = Find(HudRoot);
            if (!root)
            {
                root = new GameObject(HudRoot);
                SceneManager.MoveGameObjectToScene(root, scene);
                Undo.RegisterCreatedObjectUndo(root, "Criar HUD V27");
            }
            if (!root.activeSelf) { Undo.RecordObject(root, "Ativar HUD V27"); root.SetActive(true); }
            SRHUDV27 hud = root.GetComponent<SRHUDV27>();
            if (!hud) hud = Undo.AddComponent<SRHUDV27>(root);
            if (!root.GetComponent<SRHUDV27EventRelay>())
                Undo.AddComponent<SRHUDV27EventRelay>(root);
            Undo.RecordObject(hud, "Configurar HUD V27");
            hud.enabled = true;
            hud.hideLegacyPanels = true;
            hud.readLegacyHud = true;
            var player = SceneObjects().FirstOrDefault(g => g.name == "Scooby");
            if (player) hud.scooby = player.transform;

            var saved = root.GetComponent<SRHUDV27InstallState>();
            if (!saved) saved = Undo.AddComponent<SRHUDV27InstallState>(root);
            int disabled = 0;
            if (hideOldHud)
            {
                foreach (MonoBehaviour previous in FindOldHudVisuals())
                {
                    if (!previous || !previous.enabled) continue;
                    Undo.RecordObject(previous, "Desativar somente visual antigo V26");
                    previous.enabled = false;
                    if (!saved.legacyHudDisabled.Contains(previous)) saved.legacyHudDisabled.Add(previous);
                    disabled++;
                }
            }

            int anchors = installKnownPrompts ? InstallPromptAnchors(player ? player.transform : null) : 0;
            EditorUtility.SetDirty(hud);
            EditorUtility.SetDirty(saved);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report = "HUD V27 INSTALADA\nCena: " + scene.name + "\nBackup: " + backup +
                     "\nHUDs V26 anteriores desativados: " + disabled +
                     "\nPrompts conectados: " + anchors +
                     "\n\nO jogo usa apenas um HUD visual: coracoes, biscoitos, objetivo e prompts.\n" +
                     "Proximo passo: execute a ferramenta 27.1 para ocultar IMGUI runtime com backup.\n" +
                     "Nao desativamos scripts de gameplay ou logica OnGUI desconhecida.";
            if (showConsoleWarnings) Debug.Log(report);
        }
        catch (Exception e)
        {
            report = "INSTALACAO INTERROMPIDA. BACKUP DISPONIVEL: " + backup + "\n" + e;
            Debug.LogException(e);
        }
        finally { Undo.CollapseUndoOperations(undoGroup); }
    }

    private int InstallPromptAnchors(Transform player)
    {
        int added = 0;
        var all = SceneObjects().ToList();
        foreach (var obj in all)
        {
            if (!obj || obj.name == HudRoot || obj.transform.IsChildOf(Find(HudRoot).transform)) continue;
            string n = obj.name.ToLowerInvariant();
            string label = null;
            int priority = 8;
            if (n == "sr_dogbowlstation_v25") { label = "Comer / Beber"; priority = 25; }
            else if ((n.Contains("bautesouro_esconderijo") || n.Contains("bautesouro")) &&
                     HasInteractionComponent(obj, "bau", "esconderijo", "chest"))
            { label = "Interagir com o baú"; priority = 12; }
            else if (HasInteractionComponent(obj, "arrast", "drag", "grab") &&
                     (obj.GetComponent<Rigidbody>() || obj.GetComponentInParent<Rigidbody>()))
            { label = "Agarrar / Arrastar"; priority = 9; }
            if (label == null) continue;

            var source = obj.GetComponent<SRHUDPromptSourceV27>();
            if (!source) { source = Undo.AddComponent<SRHUDPromptSourceV27>(obj); added++; }
            Undo.RecordObject(source, "Conectar prompt V27");
            source.scooby = player;
            if (n == "sr_dogbowlstation_v25")
            {
                Transform food = obj.transform.Find("Pote_Racao");
                Transform water = obj.transform.Find("Pote_Agua");
                source.interactionCenter = food ? food : water;
            }
            source.actionLabel = label;
            source.keyLabel = "G";
            source.priority = priority;
            source.range = n == "sr_dogbowlstation_v25" ? 1.35f : 1.45f;
        }
        return added;
    }

    private static bool HasInteractionComponent(GameObject go, params string[] fragments)
    {
        foreach (MonoBehaviour component in go.GetComponents<MonoBehaviour>())
        {
            if (!component) continue;
            string typeName = component.GetType().Name.ToLowerInvariant();
            foreach (string frag in fragments)
                if (typeName.Contains(frag)) return true;
        }
        return false;
    }

    private void Validate()
    {
        GameObject root = Find(HudRoot);
        var hud = root ? root.GetComponent<SRHUDV27>() : null;
        int oldActive = FindOldHudVisuals().Count(c => c.enabled);
        int prompts = SceneObjects().Sum(o => o.GetComponents<SRHUDPromptSourceV27>().Length);
        report = "VALIDACAO V27 (CENA)\n" +
                 "HUD em Canvas: " + (hud && hud.enabled ? "OK" : "FALTA") + "\n" +
                 "HUDs antigos ainda ativos: " + oldActive + "\n" +
                 "Adaptadores de prompt: " + prompts + "\n" +
                 "Coracoes e objetivos: " + (hud ? "criacao automatica ao entrar em Play" : "FALTA") + "\n\n" +
                 "Nao e possivel validar todos os scripts OnGUI da maquina por este pacote sozinho.\n" +
                 "Use a auditoria 27.1 e teste coracoes, biscoitos, G, bau, objetos moveis e ESC em Play.";
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode."; return; }
        Scene scene = SceneManager.GetActiveScene();
        GameObject root = Find(HudRoot);
        if (!root) { report = "HUD V27 ausente."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = Backup(scene);
        SRHUDV27InstallState state = root.GetComponent<SRHUDV27InstallState>();
        if (state)
        {
            foreach (MonoBehaviour component in state.legacyHudDisabled)
                if (component) { Undo.RecordObject(component, "Restaurar HUD anterior"); component.enabled = true; }
        }
        foreach (var gameObject in SceneObjects().ToList())
        {
            if (!gameObject || gameObject == root) continue;
            SRHUDPromptSourceV27 adapter = gameObject.GetComponent<SRHUDPromptSourceV27>();
            if (adapter) Undo.DestroyObjectImmediate(adapter);
        }
        Undo.DestroyObjectImmediate(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "Objetos V27 revertidos. Backup: " + backup +
                 "\nIMPORTANTE: guardas adicionadas em scripts OnGUI pela ferramenta 27.1 sao arquivos C# separados; restaure seus backups se quiser reverter tambem esses ajustes.";
    }
}
#endif
