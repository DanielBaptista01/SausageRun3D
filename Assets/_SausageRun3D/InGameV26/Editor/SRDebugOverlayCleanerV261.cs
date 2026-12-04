#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV26;

/// <summary>
/// Localiza a origem do painel de debug IMGUI [63 MOUSE], faz backup do codigo-fonte
/// e permite desativar somente a funcao OnGUI desse script, preservando Update/fisica/IA.
/// Nao tenta adivinhar arquivos caso nao encontre os marcadores caracteristicos.
/// </summary>
public sealed class SRDebugOverlayCleanerV261 : EditorWindow
{
    private const string HudName = "SR_InGameUI_V26";
    private const string Marker = "SR_V261_DEBUG_GUI_GUARD";
    private const string BackupDir = "Assets/_SausageRun3D/InGameV26/BackupScriptsV261";

    private readonly List<string> matches = new List<string>();
    private Vector2 scroll;
    private int selected;
    private bool confirmHideEntireGui;
    private string report = "Execute o diagnostico. Esta ferramenta nao altera o gameplay automaticamente.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/26.1 - Remover painel debug e melhorar HUD")]
    public static void Open()
    {
        GetWindow<SRDebugOverlayCleanerV261>("HUD V26.1");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD V26.1", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Atualiza o HUD com letras maiores e mais contraste. Detecta a origem do painel [63 MOUSE] e oferece uma correcao reversivel da funcao OnGUI, sem desativar o script inteiro.", MessageType.Info);
        EditorGUILayout.Space(7);
        if (GUILayout.Button("1 - DIAGNOSTICAR HUD E PAINEL INFERIOR", GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - ATIVAR HUD V26.1 COM BACKUP DA CENA", GUILayout.Height(36))) ActivateHud();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("ORIGEM DO PAINEL [63 MOUSE]", EditorStyles.boldLabel);
        if (matches.Count > 0)
        {
            selected = EditorGUILayout.Popup("Script encontrado", Mathf.Clamp(selected, 0, matches.Count - 1), matches.ToArray());
            confirmHideEntireGui = EditorGUILayout.ToggleLeft("Confirmo: ocultar a funcao OnGUI do script selecionado em Play", confirmHideEntireGui);
            EditorGUILayout.HelpBox("Oculte apenas se esta funcao desenha o debug. Chamadas Update, interacoes e logica de jogo do mesmo script permanecerao ativas. Faz copia .cs.txt antes de modificar.", MessageType.Warning);
        }
        else
        {
            EditorGUILayout.HelpBox("Nenhum script identificado ainda. O diagnostico procura marcadores exatos e nao desativa componentes por tentativa.", MessageType.None);
        }
        using (new EditorGUI.DisabledScope(matches.Count == 0 || !confirmHideEntireGui))
        {
            if (GUILayout.Button("3 - BACKUP + OCULTAR PAINEL DEBUG DO SCRIPT SELECIONADO", GUILayout.Height(36))) SuppressDebug();
        }
        EditorGUILayout.Space(9);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static SRCompactHudV26 FindHud()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (var hud in root.GetComponentsInChildren<SRCompactHudV26>(true))
                if (hud && hud.transform.parent && hud.transform.parent.name == HudName || hud && hud.gameObject.name == HudName)
                    return hud;
        }
        return null;
    }

    private static bool HasStrongMarker(string content)
    {
        string[] strong =
        {
            "[63 MOUSE]", "Aguardando entrada no bau", "Aguardando entrada no baú",
            "bau=NAO DETECTADO", "baú=NÃO DETECTADO"
        };
        foreach (var marker in strong)
            if (content.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return content.IndexOf("yaw=", StringComparison.OrdinalIgnoreCase) >= 0 &&
               content.IndexOf("amostras=", StringComparison.OrdinalIgnoreCase) >= 0 &&
               content.IndexOf("tampa", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void Diagnose()
    {
        matches.Clear();
        selected = 0;
        confirmHideEntireGui = false;
        SRCompactHudV26 hud = FindHud();
        var all = AssetDatabase.GetAllAssetPaths();
        int checkedFiles = 0;
        foreach (string path in all)
        {
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
            if (path.Contains("/InGameV26/")) continue;
            string contents;
            try { contents = File.ReadAllText(path); }
            catch { continue; }
            checkedFiles++;
            if (!HasStrongMarker(contents)) continue;
            matches.Add(path);
        }

        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V26.1 (SEM ALTERAR A CENA)");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("HUD V26: " + (hud ? "INSTALADO" : "NAO ENCONTRADO"));
        if (hud)
        {
            sb.AppendLine("HUD habilitado: " + hud.enabled);
            sb.AppendLine("Exibir HUD compacto: " + hud.showCompactHud);
            sb.AppendLine("Ocultar UI antiga: " + hud.hideLegacyUGUITexts);
        }
        sb.AppendLine("Scripts C# analisados: " + checkedFiles);
        sb.AppendLine("Possiveis origens do debug inferior: " + matches.Count);
        foreach (string path in matches)
        {
            string source;
            try { source = File.ReadAllText(path); }
            catch { continue; }
            int guiCount = Regex.Matches(source, @"\bvoid\s+OnGUI\s*\(\s*\)\s*\{").Count;
            sb.AppendLine("- " + path + " | OnGUI: " + guiCount +
                          (source.Contains(Marker) ? " | JA CORRIGIDO" : ""));
        }
        if (matches.Count == 0)
        {
            sb.AppendLine("Nao localizei a origem por marcadores exatos. Sem desativar scripts de gameplay automaticamente.");
            sb.AppendLine("No editor de codigo, procure por: [63 MOUSE] ou Aguardando entrada no bau.");
        }
        else
        {
            sb.AppendLine("A etapa 3 faz backup do .cs e insere uma guarda no OnGUI encontrado, quando o arquivo tem exatamente um metodo OnGUI.");
        }
        report = sb.ToString();
        Repaint();
    }

    private void ActivateHud()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode antes de aplicar.";
            return;
        }
        SRCompactHudV26 hud = FindHud();
        if (!hud)
        {
            report = "O objeto SR_InGameUI_V26 com SRCompactHudV26 nao esta na cena. Instale a V26 primeiro.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string saved = BackupScene(SceneManager.GetActiveScene());
        if (string.IsNullOrEmpty(saved))
        {
            report = "Falha ao criar backup; nenhuma alteracao aplicada.";
            return;
        }

        Undo.RecordObject(hud, "Ativar HUD limpo V26.1");
        hud.enabled = true;
        hud.showCompactHud = true;
        hud.hideLegacyUGUITexts = true;
        hud.hideLegacyDebugText = true;
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        report = "HUD V26.1 ativado. Backup: " + saved +
                 "\nPare e entre novamente no Play para ver o HUD reorganizado, sem barra inferior.";
    }

    private static string BackupScene(Scene scene)
    {
        if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path)) return null;
        try
        {
            string dir = "Assets/_SausageRun3D/InGameV26/SceneBackups";
            Directory.CreateDirectory(dir);
            string name = scene.name + "_ANTES_HUD_V261_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            string path = Path.Combine(dir, name).Replace('\\', '/');
            File.Copy(scene.path, path);
            AssetDatabase.Refresh();
            return path;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            return null;
        }
    }

    private void SuppressDebug()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode.";
            return;
        }
        if (matches.Count == 0 || !confirmHideEntireGui) return;
        string path = matches[Mathf.Clamp(selected, 0, matches.Count - 1)];
        string contents = File.ReadAllText(path);
        if (!HasStrongMarker(contents))
        {
            report = "O codigo mudou desde o diagnostico. Execute o diagnostico novamente.";
            return;
        }
        if (contents.Contains(Marker))
        {
            report = "O script ja contem a guarda V26.1. Nao sera modificado novamente: " + path;
            return;
        }
        var expressions = Regex.Matches(contents, @"\bvoid\s+OnGUI\s*\(\s*\)\s*\{");
        if (expressions.Count != 1)
        {
            report = "Operacao bloqueada: encontrado(s) " + expressions.Count +
                     " metodo(s) OnGUI no arquivo. Necessaria revisao manual de: " + path;
            return;
        }

        // A insercao preserva todo o restante do arquivo e apenas impede o desenho IMGUI
        // em tempo de execucao; a logica Update, fisica, eventos e funcoes continuam ativas.
        int insert = expressions[0].Index + expressions[0].Length;
        string guard = "\n        if (global::SausageRun3D.InGameV26.SRLegacyDebugOverlayGateV261.SuppressDebugOverlay) return; // " + Marker + "\n";
        string backupPath;
        try
        {
            Directory.CreateDirectory(BackupDir);
            string filename = Path.GetFileName(path);
            backupPath = BackupDir + "/" + filename + "_ANTES_V261_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".txt";
            File.Copy(path, backupPath);
            File.WriteAllText(path, contents.Insert(insert, guard), Encoding.UTF8);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
        }
        catch (Exception ex)
        {
            report = "Falha na alteracao do script: " + ex.Message;
            Debug.LogException(ex);
            return;
        }
        report = "GUARDA V26.1 APLICADA\nArquivo: " + path +
                 "\nBackup da origem: " + backupPath +
                 "\nO OnGUI deste script nao sera desenhado durante Play (flag default: true).\n" +
                 "O componente e toda a logica de jogo continuam ativos. Para reverter, restaure o codigo do backup e preserve o .meta original.";
    }
}
#endif
