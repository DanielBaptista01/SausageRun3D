#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV30;

/// <summary>
/// Instalador isolado. NÃO altera BauTesouroEsconderijo nem fonte da HUD V27;
/// desabilita somente componentes SRHUDPromptSourceV27 cujo actionLabel é
/// "Interagir com o baú", preservando o estado anterior com backup da cena.
/// </summary>
public sealed class SRChestHUDInstallerV30 : EditorWindow
{
    private const string BackupDirectory = "Assets/_SausageRun3D/InGameV30/ChestHUD/SceneBackups";
    private Transform scooby;
    private SRChestHUDV30 hud;
    private bool muteOriginalInstructions = true;
    private bool fallbackPosition = true;
    private string lookKey = "MOUSE";
    private string lidKey = "F";
    private string exitKey = "ESPAÇO";
    private string report = "Abra a CENA JOGÁVEL (não o menu), pare o Play e execute DIAGNOSTICAR.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/30 - Bau HUD interno sem G")]
    private static void Open() { GetWindow<SRChestHUDInstallerV30>("Baú HUD V30"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD DO BAÚ V30", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Remove SOMENTE a fonte visual G - Interagir com o baú (4 instâncias encontradas na cena analisada). " +
            "O baú original permanece funcionando. Exibe 3 cartões horizontais (MOUSE, F, ESPAÇO) exclusivamente quando Scooby estiver dentro.", MessageType.Info);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        hud = (SRChestHUDV30)EditorGUILayout.ObjectField("HUD interno", hud, typeof(SRChestHUDV30), true);
        EditorGUILayout.LabelField("TECLAS EXIBIDAS (ajuste conforme BauTesouroEsconderijo)", EditorStyles.boldLabel);
        lookKey = EditorGUILayout.TextField("Olhar esquerda / direita", lookKey);
        lidKey = EditorGUILayout.TextField("Abrir/fechar tampa", lidKey);
        exitKey = EditorGUILayout.TextField("Sair do baú", exitKey);
        fallbackPosition = EditorGUILayout.ToggleLeft("Detectar Scooby próximo ao pontoInterior se não houver estado no script", fallbackPosition);
        muteOriginalInstructions = EditorGUILayout.ToggleLeft("Enquanto dentro, ocultar instruções OnGUI antigas DO BAÚ (não afeta controles)", muteOriginalInstructions);
        EditorGUILayout.HelpBox("V30.1: o olhar para esquerda/direita é pelo MOUSE, não por A/D. A troca é apenas visual, sem modificar câmera ou controles. Confira F e a tecla de sair no gameplay.", MessageType.None);
        EditorGUILayout.Space(5);
        if (GUILayout.Button("1 - DIAGNOSTICAR BAÚ + 4 PROMPTS G", GUILayout.Height(33))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR HUD V30", GUILayout.Height(37))) Install();
        if (GUILayout.Button("3 - VALIDAR ESTADO DO BAÚ (EM PLAY)", GUILayout.Height(31))) Validate();
        if (GUILayout.Button("4 - PREVISUALIZAR HUD POR 3s (EM PLAY)", GUILayout.Height(30)))
        {
            Resolve();
            if (EditorApplication.isPlaying && hud) hud.PreviewForSeconds(3f);
            else report = "Entre em Play na cena jogável antes da prévia visual.";
        }
        if (GUILayout.Button("5 - REVERTER APENAS V30", GUILayout.Height(30))) Revert();
        EditorGUILayout.Space(5);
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

    private static List<MonoBehaviour> FindChestComponents()
    {
        var result = new List<MonoBehaviour>();
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                if (m && m.GetType().Name == "BauTesouroEsconderijo") result.Add(m);
        return result;
    }

    private static string GetLabel(MonoBehaviour script)
    {
        if (!script) return "";
        var field = script.GetType().GetField("actionLabel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(string)) return "";
        try { return (string)field.GetValue(script) ?? ""; }
        catch (Exception) { return ""; }
    }

    private static List<MonoBehaviour> FindChestPromptSources()
    {
        var result = new List<MonoBehaviour>();
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
            {
                if (!m || m.GetType().Name != "SRHUDPromptSourceV27") continue;
                string label = GetLabel(m).Trim().ToLowerInvariant();
                if (label.Contains("interagir") && (label.Contains("baú") || label.Contains("bau")))
                    result.Add(m);
            }
        return result;
    }

    private void Resolve()
    {
        if (!hud)
            foreach (GameObject go in SceneObjects())
            {
                var m = go.GetComponent<SRChestHUDV30>();
                if (m) { hud = m; break; }
            }
        if (!scooby)
            foreach (GameObject go in SceneObjects())
                if (go.name == "Scooby") { scooby = go.transform; break; }
    }

    private static string BoolNames(MonoBehaviour script)
    {
        var sb = new StringBuilder();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (FieldInfo field in script.GetType().GetFields(flags))
            if (field.FieldType == typeof(bool)) sb.Append(field.Name).Append("; ");
        foreach (PropertyInfo prop in script.GetType().GetProperties(flags))
            if (prop.PropertyType == typeof(bool) && prop.CanRead && prop.GetIndexParameters().Length == 0)
                sb.Append(prop.Name).Append("; ");
        return sb.Length > 0 ? sb.ToString() : "nenhum bool encontrado";
    }

    private void Diagnose()
    {
        Resolve();
        Scene scene = SceneManager.GetActiveScene();
        List<MonoBehaviour> chests = FindChestComponents();
        List<MonoBehaviour> sources = FindChestPromptSources();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNÓSTICO V30 - NÃO MODIFICA CENA");
        sb.AppendLine("Cena: " + scene.name + " | Jogador: " + (scooby ? scooby.name : "AUSENTE"));
        sb.AppendLine("BauTesouroEsconderijo: " + chests.Count);
        sb.AppendLine("Fontes HUD 'G - Interagir com o baú': " + sources.Count);
        foreach (MonoBehaviour m in sources)
            sb.AppendLine(" - " + m.transform.name + " | enabled=" + m.enabled + " | actionLabel=" + GetLabel(m));
        foreach (MonoBehaviour chest in chests)
            sb.AppendLine("BAÚ: " + chest.name + " | bools em runtime: " + BoolNames(chest));
        sb.AppendLine("HUD V30 instalado: " + (hud ? "SIM" : "NÃO"));
        if (hud)
            sb.AppendLine("Estado runtime: " + hud.IsInside + " | fonte: " + hud.DetectionInfo);
        sb.AppendLine("Nota: os 4 avisos G listados são componentes de UI; desativá-los não desativa a entrada real no baú, que pertence ao BauTesouroEsconderijo.");
        report = sb.ToString();
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE Play e abra uma cena jogável SALVA antes de instalar."; return; }
        Resolve();
        var chests = FindChestComponents();
        var sources = FindChestPromptSources();
        if (!scooby || chests.Count == 0 || sources.Count == 0)
        {
            report = "Instalação bloqueada: selecione Scooby e confirme que existem BauTesouroEsconderijo e fontes SRHUDPromptSourceV27 com o texto exato do baú. " +
                     "Scooby=" + (scooby ? "OK" : "NÃO") + "; baús=" + chests.Count + "; fontes=" + sources.Count;
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(BackupDirectory);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string baseName = Path.GetFileNameWithoutExtension(scene.path);
        string backup = BackupDirectory + "/" + baseName + "_ANTES_V30_" + stamp + ".unity";
        int number = 0;
        while (File.Exists(backup)) backup = BackupDirectory + "/" + baseName + "_ANTES_V30_" + stamp + "_" + (++number) + ".unity";
        try { File.Copy(scene.path, backup); AssetDatabase.ImportAsset(backup); }
        catch (Exception e) { report = "FALHA AO CRIAR BACKUP: " + e.Message; return; }

        if (!hud)
        {
            var host = new GameObject("SR_ChestHUD_V30");
            Undo.RegisterCreatedObjectUndo(host, "Criar HUD do baú V30");
            SceneManager.MoveGameObjectToScene(host, scene);
            hud = Undo.AddComponent<SRChestHUDV30>(host);
        }
        Undo.RecordObject(hud, "Configurar HUD interno do baú V30");
        hud.scooby = scooby;
        hud.chests = chests;
        hud.lookKey = lookKey;
        hud.lookText = "Olhar à esquerda / direita";
        hud.lidKey = lidKey;
        hud.exitKey = exitKey;
        hud.allowPositionFallback = fallbackPosition;
        hud.muteOriginalChestInstructionsWhileInside = muteOriginalInstructions;
        if (hud.chestPromptSources == null) hud.chestPromptSources = new List<MonoBehaviour>();
        int disabled = 0;
        foreach (MonoBehaviour source in sources)
        {
            if (!source || !source.enabled) continue;
            Undo.RecordObject(source, "Remover SOMENTE aviso G do baú");
            source.enabled = false;
            if (!hud.chestPromptSources.Contains(source)) hud.chestPromptSources.Add(source);
            EditorUtility.SetDirty(source);
            disabled++;
        }
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "HUD V30 INSTALADA | " + scene.name +
            "\nBackup da cena: " + backup +
            "\nFontes G do baú DESATIVADAS: " + disabled +
            "\nBaús monitorados: " + hud.chests.Count +
            "\nHud: 'DENTRO DO BAÚ' com MOUSE, F, ESPAÇO em uma linha." +
            "\nAgora valide em PLAY. NÃO foi modificado o script de interação BauTesouroEsconderijo.";
    }

    private void Validate()
    {
        Resolve();
        if (!EditorApplication.isPlaying)
        { report = "VALIDAR exige Play Mode na cena jogável."; return; }
        if (!hud) { report = "HUD V30 ausente. Execute o instalador em Edit Mode."; return; }
        report = "VALIDAÇÃO V30 EM PLAY" +
            "\nDentro do baú: " + (hud.IsInside ? "SIM" : "NÃO") +
            "\nBaú selecionado: " + hud.ActiveChestName +
            "\nFonte do estado: " + hud.DetectionInfo +
            "\nSe a prévia visual funciona mas o estado continua NÃO depois de ENTRAR," +
            " vincule ReportEnteredChest/ReportExitedChest aos eventos originais de BauTesouroEsconderijo." +
            "\nPrévia (botão 4) verifica somente a renderização; não executa nenhuma interação.";
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "PARE Play para reverter."; return; }
        Resolve();
        if (!hud) { report = "HUD V30 não encontrado; nada a reverter."; return; }
        if (!EditorUtility.DisplayDialog("Reverter HUD V30?", "Restaurar somente as fontes G do baú desativadas pela V30 e remover o componente V30? O backup ficará preservado.", "Reverter", "Cancelar")) return;
        Scene scene = SceneManager.GetActiveScene();
        int n = 0;
        foreach (MonoBehaviour source in hud.chestPromptSources)
        {
            if (!source) continue;
            Undo.RecordObject(source, "Restaurar fonte G do baú");
            source.enabled = true;
            EditorUtility.SetDirty(source);
            n++;
        }
        GameObject host = hud.gameObject;
        if (host.name == "SR_ChestHUD_V30" && host.GetComponents<Component>().Length == 2)
            Undo.DestroyObjectImmediate(host);
        else Undo.DestroyObjectImmediate(hud);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "REVERSÃO V30: fontes G reativadas=" + n + ". O backup de cena foi mantido.";
    }
}
#endif
