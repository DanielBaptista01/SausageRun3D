#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Audita OnGUI em scripts de runtime e suprime somente metodos que desenham UI sem
/// receber cliques. Nunca desabilita componentes de gameplay. Cria backup de cada .cs.
/// </summary>
public sealed class SROnGUIMigratorV27 : EditorWindow
{
    private const string BackupDir = "Assets/_SausageRun3D/InGameV27/ScriptBackups";
    private const string GuardMarker = "SR_V27_ONGUI_GUARD";
    private const string Expression = @"\bvoid\s+OnGUI\s*\(\s*\)\s*\{";
    private readonly List<FoundScript> results = new List<FoundScript>();
    private string report = "Clique em DIAGNOSTICAR para procurar os painéis IMGUI nos scripts do projeto.";
    private bool confirmed;
    private Vector2 scroll;

    private sealed class FoundScript
    {
        public string path;
        public string source;
        public List<FoundMethod> methods = new List<FoundMethod>();
    }
    private sealed class FoundMethod
    {
        public int openingBrace;
        public int closingBrace;
        public bool displayOnly;
        public bool alreadyGuarded;
        public string reason;
    }

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27.1 - Auditar e migrar paineis OnGUI")]
    public static void Open()
    {
        GetWindow<SROnGUIMigratorV27>("OnGUI V27.1");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(9);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | MIGRADOR OnGUI V27.1", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Migra painéis apenas visuais (GUI.Label/Box/GUILayout.Label) para a HUD V27. Componentes de gameplay permanecem ativos. Scripts que contêm GUI.Button, Event.current ou campos editáveis não são alterados automaticamente.", MessageType.Info);
        if (GUILayout.Button("1 - DIAGNOSTICAR SCRIPTS OnGUI", GUILayout.Height(38))) Diagnose();
        confirmed = EditorGUILayout.ToggleLeft("Confirmo: fazer backup e ocultar em Play somente os painéis visuais detectados", confirmed);
        using (new EditorGUI.DisabledScope(!confirmed || results.Count == 0))
        {
            if (GUILayout.Button("2 - BACKUP + OCULTAR PAINEIS VISUAIS OnGUI", GUILayout.Height(38))) Apply();
        }
        EditorGUILayout.HelpBox("NÃO oculta OnGUI que tenha botões de gameplay ou manipulação de entradas. Esses scripts aparecem no relatório para migração manual por evento sem perda de mecânicas.", MessageType.Warning);
        EditorGUILayout.Space(9);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static bool IsRuntimeScript(string path, string content)
    {
        if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
            !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return false;
        if (path.Contains("/Editor/") || path.Contains("/EditorTools/") ||
            path.Contains("/InGameV27/") || path.Contains("/ScriptBackups/")) return false;
        if (content.Contains(": EditorWindow") || content.Contains(":EditorWindow") ||
            content.Contains(": UnityEditor.Editor") || content.Contains("[CustomEditor")) return false;
        return Regex.IsMatch(content, @"\bvoid\s+OnGUI\s*\(\s*\)\s*\{");
    }

    private static int MatchingBrace(string source, int opening)
    {
        int depth = 0;
        bool lineComment = false, blockComment = false, str = false, verbatim = false, chr = false;
        for (int i = opening; i < source.Length; i++)
        {
            char c = source[i];
            char n = i + 1 < source.Length ? source[i + 1] : '\0';
            if (lineComment) { if (c == '\n') lineComment = false; continue; }
            if (blockComment) { if (c == '*' && n == '/') { i++; blockComment = false; } continue; }
            if (str)
            {
                if (verbatim && c == '"' && n == '"') { i++; continue; }
                if (c == '"') { str = false; verbatim = false; }
                else if (!verbatim && c == '\\') i++;
                continue;
            }
            if (chr) { if (c == '\\') i++; else if (c == '\'') chr = false; continue; }
            if (c == '/' && n == '/') { lineComment = true; i++; continue; }
            if (c == '/' && n == '*') { blockComment = true; i++; continue; }
            if (c == '@' && n == '"') { str = true; verbatim = true; i++; continue; }
            if (c == '"') { str = true; continue; }
            if (c == '\'') { chr = true; continue; }
            if (c == '{') depth++;
            else if (c == '}') { depth--; if (depth == 0) return i; }
        }
        return -1;
    }

    private static FoundScript ScanOne(string path, string contents)
    {
        var script = new FoundScript { path = path, source = contents };
        foreach (Match match in Regex.Matches(contents, Expression))
        {
            int brace = match.Index + match.Length - 1;
            int end = MatchingBrace(contents, brace);
            if (end <= brace) continue;
            string body = contents.Substring(brace + 1, end - brace - 1);
            bool already = body.Contains(GuardMarker) || body.Contains("SR_V261_DEBUG_GUI_GUARD");
            bool drawing = Regex.IsMatch(body, @"\b(?:GUI|GUILayout)\s*\.") ||
                           body.Contains("GUI.skin") || body.Contains("GUIContent");
            bool interactive = Regex.IsMatch(body,
                @"\b(?:GUI|GUILayout)\s*\.\s*(?:Button|Toggle|TextField|PasswordField|TextArea|SelectionGrid|Toolbar|HorizontalSlider|VerticalSlider|Window|ModalWindow|DragWindow)") ||
                body.Contains("Event.current") || body.Contains("HandleUtility") ||
                body.Contains("Input.Get") || body.Contains("Input.mouse");
            string reason = already ? "ja protegido" : interactive ? "CONTEM INPUT/BOTOES (revisar)" :
                drawing ? "somente desenho" : "sem comandos GUI detectados (revisar)";
            script.methods.Add(new FoundMethod
            {
                openingBrace = brace, closingBrace = end, alreadyGuarded = already,
                displayOnly = drawing && !interactive && !already,
                reason = reason
            });
        }
        return script;
    }

    private void Diagnose()
    {
        results.Clear();
        confirmed = false;
        int checkedCount = 0, safe = 0, interactive = 0, protectedCount = 0;
        var sb = new StringBuilder();
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/") || !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
            string contents;
            try { contents = File.ReadAllText(path); }
            catch { continue; }
            checkedCount++;
            if (!IsRuntimeScript(path, contents)) continue;
            var script = ScanOne(path, contents);
            if (script.methods.Count == 0) continue;
            results.Add(script);
            foreach (var method in script.methods)
            {
                if (method.displayOnly) safe++;
                else if (method.alreadyGuarded) protectedCount++;
                else interactive++;
            }
        }
        sb.AppendLine("AUDITORIA DE OnGUI - SOMENTE LEITURA");
        sb.AppendLine("Arquivos analisados: " + checkedCount);
        sb.AppendLine("Arquivos com OnGUI runtime: " + results.Count);
        sb.AppendLine("Métodos visuais migráveis: " + safe);
        sb.AppendLine("Já protegidos: " + protectedCount);
        sb.AppendLine("Não migráveis automaticamente: " + interactive);
        sb.AppendLine("---");
        foreach (var script in results)
        {
            sb.AppendLine(script.path);
            foreach (var method in script.methods) sb.AppendLine("  - " + method.reason);
        }
        sb.AppendLine("---");
        sb.AppendLine("Um botão interativo em OnGUI pode conter lógica de gameplay; desativá-lo cegamente seria perigoso.");
        sb.AppendLine("Após migrar os painéis visuais, os interativos precisam ser conectados ao HUD por callbacks dos scripts originais.");
        report = sb.ToString();
    }

    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode."; return; }
        if (!confirmed) return;
        Directory.CreateDirectory(BackupDir);
        var sb = new StringBuilder();
        int edited = 0, guards = 0;
        foreach (var script in results)
        {
            var targets = new List<FoundMethod>();
            foreach (var method in script.methods) if (method.displayOnly) targets.Add(method);
            if (targets.Count == 0) continue;
            string current = File.ReadAllText(script.path);
            if (!string.Equals(current, script.source, StringComparison.Ordinal))
            {
                sb.AppendLine("IGNORADO (arquivo mudou): " + script.path);
                continue;
            }
            string path = BackupDir + "/" + Path.GetFileName(script.path) + "_ANTES_V27_" +
                          DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".txt";
            try
            {
                File.Copy(script.path, path, false);
                var replacement = new StringBuilder(current);
                // Reverse order so earlier indexes remain valid.
                targets.Sort((a,b) => b.openingBrace.CompareTo(a.openingBrace));
                foreach (var method in targets)
                {
                    replacement.Insert(method.openingBrace + 1,
                        "\n        if (UnityEngine.Application.isPlaying && UnityEngine.GameObject.Find(\"SR_InGameHUD_V27\") != null) return; // " + GuardMarker + "\n");
                    guards++;
                }
                File.WriteAllText(script.path, replacement.ToString(), new UTF8Encoding(false));
                edited++;
                sb.AppendLine("ALTERADO: " + script.path + " | backup: " + path);
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERRO: " + script.path + ": " + ex.Message);
                Debug.LogException(ex);
            }
        }
        sb.Insert(0, "MIGRACAO V27.1\nScripts: " + edited + " | OnGUI visuais guardados: " + guards +
                  "\nOs scripts de gameplay permanecem ativos.\n\n");
        sb.AppendLine("Os OnGUI interativos foram intencionalmente preservados para nao quebrar botoes. Veja o diagnostico.");
        report = sb.ToString();
        Debug.Log(report);
        AssetDatabase.Refresh();
    }
}
#endif
