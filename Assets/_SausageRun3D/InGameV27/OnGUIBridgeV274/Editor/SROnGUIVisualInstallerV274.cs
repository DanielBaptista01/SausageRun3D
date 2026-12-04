#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.VisualOnlyV273;

/// <summary>
/// V27.4: redireciona APENAS desenhos GUI.Box/Label feitos dentro de OnGUI
/// para o SRCanvasGuiBridgeV273. Nao mexe em GUI.Button, Input, IA e callbacks.
/// Cria backup por arquivo + da cena e informa o que nao pode migrar sozinho.
/// </summary>
public sealed class SROnGUIVisualInstallerV274 : EditorWindow
{
    private const string Root = "SR_OnGUI_CanvasBridge_V273";
    private const string Marker = "SR_V274_RELAY";
    private const string Backups = "Assets/_SausageRun3D/InGameV27/OnGUIBridgeV274/ScriptBackups";
    private const string SceneBackups = "Assets/_SausageRun3D/InGameV27/OnGUIBridgeV274/SceneBackups";
    private static readonly Regex OnGui = new Regex(@"\bvoid\s+OnGUI\s*\(\s*\)\s*\{", RegexOptions.Compiled);
    private static readonly Regex Draw = new Regex(@"(?<![\w\.])(?:UnityEngine\s*\.\s*)?GUI\s*\.\s*(Box|Label)\s*\(", RegexOptions.Compiled);
    private static readonly Regex OtherGui = new Regex(@"\b(?:GUILayout|GUI)\s*\.\s*(Button|Toggle|TextField|TextArea|HorizontalSlider|VerticalSlider|Window|ModalWindow|SelectionGrid|Toolbar|Label|Box)\s*\(", RegexOptions.Compiled);
    private readonly List<Candidate> candidates = new List<Candidate>();
    private string report = "Execute o diagnostico. A ferramenta nao altera a cena antes da sua confirmacao.";
    private bool confirm;
    private bool includeAllProjectScripts;
    private Vector2 scroll;

    private sealed class Candidate
    {
        internal string path;
        internal string source;
        internal string proxy;
        internal int visualCalls;
        internal int guiControls;
        internal int layoutCalls;
        internal bool guarded;
        internal bool inputSensitive;
        internal bool converted;
        internal bool eligible;
    }
    private sealed class Edit
    {
        internal int index;
        internal int length;
        internal string replacement;
    }

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27.4 - Corrigir cards OnGUI e prompts")]
    public static void Open() { GetWindow<SROnGUIVisualInstallerV274>("HUD V27.4"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD V27.4", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A V27.4 corrige as faixas laranjas vazias e leva textos de GUI.Box/Label para cards Canvas. " +
            "As interacoes existentes continuam controladas pelos scripts originais; os cards aparecem somente enquanto forem publicados.",
            MessageType.Info);
        includeAllProjectScripts = EditorGUILayout.ToggleLeft("Incluir scripts fora da cena ativa (ex.: componentes criados em runtime)", includeAllProjectScripts);
        if (GUILayout.Button("1 - DIAGNOSTICAR OnGUI DA CENA", GUILayout.Height(34))) Diagnose();
        confirm = EditorGUILayout.ToggleLeft("Confirmo backup da cena e dos scripts antes de converter apenas desenhos", confirm);
        using (new EditorGUI.DisabledScope(!confirm || candidates.Count == 0))
        {
            if (GUILayout.Button("2 - BACKUP + APLICAR CONVERSAO VISUAL V27.4", GUILayout.Height(38))) Install();
        }
        if (GUILayout.Button("3 - VALIDAR NOVA HUD", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("4 - REVERTER SCRIPTS V27.4 (SOMENTE SE INTACTOS)", GUILayout.Height(34))) Revert();
        EditorGUILayout.HelpBox("GUI.Button/GUILayout interativos nao sao alterados: podem conter gameplay. O relatorio os identifica para migracao por callback depois de inspecionar o script original.", MessageType.Warning);
        EditorGUILayout.Space(6);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static bool IsRuntimeSource(string path)
    {
        string p = path.Replace('\\', '/');
        if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
            !p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return false;
        return p.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) < 0 &&
               p.IndexOf("/EditorTools/", StringComparison.OrdinalIgnoreCase) < 0 &&
               p.IndexOf("/ScriptBackups/", StringComparison.OrdinalIgnoreCase) < 0 &&
               p.IndexOf("/InGameV27/", StringComparison.OrdinalIgnoreCase) < 0;
    }

    private void Diagnose()
    {
        candidates.Clear();
        confirm = false;
        int converted = 0, visual = 0, buttons = 0, layouts = 0, guarded = 0;
        foreach (string path in CollectCandidatePaths())
        {
            if (!IsRuntimeSource(path)) continue;
            string src;
            try { src = File.ReadAllText(path); } catch { continue; }
            if (!src.Contains("OnGUI")) continue;
            Candidate c = Inspect(path, src);
            if (c == null) continue;
            candidates.Add(c);
            if (c.converted) converted++;
            if (c.eligible) visual += c.visualCalls;
            buttons += c.guiControls;
            layouts += c.layoutCalls;
            if (c.guarded) guarded++;
        }
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO VISUAL V27.4 | nenhuma alteracao executada");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Escopo: " + (includeAllProjectScripts ? "TODOS OS SCRIPTS do projeto (opcional)" : "componentes presentes na cena ativa"));
        sb.AppendLine("HUD V27: " + (FindInScene("SR_InGameHUD_V27") ? "encontrado" : "ausente"));
        sb.AppendLine("Bridge V27.3: " + (FindInScene(Root) ? "encontrado" : "sera criado"));
        sb.AppendLine("Scripts com OnGUI: " + candidates.Count);
        sb.AppendLine("Chamadas GUI.Box / GUI.Label migraveis: " + visual);
        sb.AppendLine("Arquivos ja convertidos V27.4: " + converted);
        sb.AppendLine("Metodos com guarda antigo: " + guarded + " (restaurar apenas se forem visuais e sem entrada)");
        sb.AppendLine("GUI interativo / botoes encontrados: " + buttons);
        sb.AppendLine("Chamadas GUILayout nao migradas: " + layouts);
        sb.AppendLine();
        foreach (Candidate c in candidates)
            sb.AppendLine((c.eligible ? "MIGRAR " : c.converted ? "JA MIGRADO " : "REVISAR ") + c.path +
                " | Box/Label=" + c.visualCalls + " | controles=" + c.guiControls +
                " | GUILayout=" + c.layoutCalls + (c.guarded ? " | GUARDA V27 ANTIGA" : "") +
                (c.inputSensitive ? " | ENTRADA/ACAO" : ""));
        sb.AppendLine("\nPara os antigos GUI.Button/GUILayout e OnGUI protegidos, e preciso inspecionar o codigo fonte original. " +
                      "Nao vamos desativar um componente que pode ser responsavel pela interacao.");
        report = sb.ToString();
        Repaint();
    }

    // Padrao seguro: limitar a conversao aos componentes que realmente estao
    // serializados na cena jogavel. O modo global e opcional e explicito.
    private IEnumerable<string> CollectCandidatePaths()
    {
        if (includeAllProjectScripts) return AssetDatabase.GetAllAssetPaths();
        Scene scene = SceneManager.GetActiveScene();
        HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!scene.IsValid()) return paths;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!component) continue;
                MonoScript script = MonoScript.FromMonoBehaviour(component);
                if (!script) continue;
                string path = AssetDatabase.GetAssetPath(script);
                if (!string.IsNullOrEmpty(path)) paths.Add(path);
            }
        }
        return paths;
    }

    private static Candidate Inspect(string path, string src)
    {
        string clean = MaskNonCode(src);
        MatchCollection methods = OnGui.Matches(clean);
        if (methods.Count == 0) return null;
        var c = new Candidate { path = path, source = src, proxy = "SRV274Relay_" + Hash(path).Substring(0, 12) };
        c.converted = src.Contains(Marker);
        foreach (Match m in methods)
        {
            int begin = m.Index + m.Length - 1;
            int end = ClosingBrace(clean, begin);
            if (end < 0) continue;
            string body = clean.Substring(begin + 1, end - begin - 1);
            c.visualCalls += Draw.Matches(body).Count;
            foreach (Match other in OtherGui.Matches(body))
            {
                string name = other.Groups[1].Value;
                if (name == "Label" || name == "Box")
                {
                    if (body.Substring(Math.Max(0, other.Index - 10), Math.Min(10, other.Index)).Contains("GUILayout")) c.layoutCalls++;
                }
                else c.guiControls++;
            }
            c.layoutCalls += Regex.Matches(body, @"\bGUILayout\s*\.\s*(?:Label|Box)\s*\(").Count;
            if (Regex.IsMatch(body, @"\bInput\s*\.|\bEvent\s*\.\s*current|\bHandleUtility\b"))
                c.inputSensitive = true;
            string sourceBody = src.Substring(begin + 1, end - begin - 1);
            if (sourceBody.Contains("SR_V27_ONGUI_GUARD") || sourceBody.Contains("SR_V261_DEBUG_GUI_GUARD")) c.guarded = true;
        }
        // Evita modificar arquivos com raw strings C# cuja mascara simples
        // nao modela todos os delimitadores (seguranca primeiro).
        c.eligible = c.visualCalls > 0 && !c.converted && !src.Contains("\"\"\"");
        return c;
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        { report = "Abra uma cena jogavel salva, fora do Play Mode."; return; }
        if (!confirm) { report = "Confirme o backup antes de aplicar."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Backups);
        Directory.CreateDirectory(SceneBackups);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        string sceneCopy = SceneBackups + "/" + scene.name + "_ANTES_V274_" + stamp + ".unity";
        try { File.Copy(scene.path, sceneCopy, false); }
        catch (Exception e) { report = "Falhou o backup da cena: " + e.Message; return; }

        GameObject root = FindInScene(Root);
        if (!root)
        {
            root = new GameObject(Root);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Criar bridge visual V27.4");
        }
        if (!root.GetComponent<SRCanvasGuiBridgeV273>())
            Undo.AddComponent<SRCanvasGuiBridgeV273>(root);
        if (!root.activeSelf) root.SetActive(true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        StringBuilder sb = new StringBuilder("V27.4 | Instalacao visual\nBackup da cena: " + sceneCopy + "\n");
        int files = 0, calls = 0, skipped = 0;
        foreach (Candidate c in candidates.Where(x => x.eligible))
        {
            string current;
            try { current = File.ReadAllText(c.path); }
            catch (Exception e) { sb.AppendLine("Sem acesso: " + c.path + " " + e.Message); skipped++; continue; }
            if (current != c.source || current.Contains(Marker))
            { sb.AppendLine("Ignorado: arquivo alterado desde diagnostico: " + c.path); skipped++; continue; }
            try
            {
                string patched = Patch(c);
                if (patched == current) { skipped++; continue; }
                string backup = Backups + "/" + Hash(c.path).Substring(0, 18) + "_" + stamp + ".txt";
                File.WriteAllText(backup, current, new UTF8Encoding(false));
                File.WriteAllText(backup + ".path.txt", c.path + "\n" + Hash(patched), new UTF8Encoding(false));
                File.WriteAllText(c.path, patched, new UTF8Encoding(false));
                files++;
                calls += c.visualCalls;
                sb.AppendLine("Convertido: " + c.path + " | backup: " + backup);
                if (c.guarded && (c.guiControls > 0 || c.layoutCalls > 0 || c.inputSensitive))
                    sb.AppendLine("  Aviso: guarda V27 antiga preservada para evitar reativar controles de gameplay.");
                if (c.guiControls > 0 || c.layoutCalls > 0)
                    sb.AppendLine("  Requer revisao: GUI.Button/GUILayout nao convertido.");
            }
            catch (Exception e)
            {
                skipped++;
                sb.AppendLine("Falha: " + c.path + " - " + e.Message);
            }
        }
        AssetDatabase.Refresh();
        report = sb.Insert(0, "SCRIPTS ATUALIZADOS: " + files + " | Box/Label: " + calls + " | pulados: " + skipped + "\n")
            .AppendLine("Os cards sem conteudo nao aparecem. Mensagens expiram quando OnGUI deixa de publica-las.")
            .AppendLine("Reabra Play para testar MARIA, agarrar, bau, comida, biscoitos, bolinha e demais eventos.").ToString();
        confirm = false;
        Repaint();
    }

    private static string Patch(Candidate c)
    {
        string source = c.source;
        // Um migrador anterior podia ter inserido um return que bloqueava
        // o OnGUI antes mesmo da publicaçao dos prompts. Restauramos SOMENTE
        // se o metodo nao contiver entrada, botoes ou GUILayout.
        if (c.guarded && c.guiControls == 0 && c.layoutCalls == 0 && !c.inputSensitive)
        {
            source = Regex.Replace(source,
                @"(?m)^[ \t]*if[^\r\n]*\breturn\s*;\s*//\s*(?:SR_V27_ONGUI_GUARD|SR_V261_DEBUG_GUI_GUARD)[^\r\n]*\r?\n?",
                "");
        }
        string clean = MaskNonCode(source);
        List<Edit> changes = new List<Edit>();
        int index = 0;
        foreach (Match m in OnGui.Matches(clean))
        {
            int opening = m.Index + m.Length - 1;
            int closing = ClosingBrace(clean, opening);
            if (closing < 0) continue;
            string body = clean.Substring(opening + 1, closing - opening - 1);
            foreach (Match call in Draw.Matches(body))
            {
                int at = opening + 1 + call.Index;
                // Exclusao: nao alterar nameof(GUI.Box) ou chamadas documentais.
                string prefix = source.Substring(Math.Max(0, at - 16), Math.Min(at, 16));
                if (Regex.IsMatch(prefix, @"nameof\s*\(\s*$")) continue;
                string id = c.proxy + "_" + index++;
                changes.Add(new Edit { index = at, length = call.Length,
                    replacement = c.proxy + "." + call.Groups[1].Value + "(\"" + id + "\", " });
            }
        }
        if (changes.Count == 0) return source;
        StringBuilder updated = new StringBuilder(source);
        foreach (Edit e in changes.OrderByDescending(x => x.index))
        {
            updated.Remove(e.index, e.length);
            updated.Insert(e.index, e.replacement);
        }
        updated.AppendLine();
        updated.AppendLine(MakeRelay(c.proxy));
        return updated.ToString();
    }

    private static string MakeRelay(string className)
    {
        // Construido SEM strings verbatim com aspas triplas (evita CS8997 da V27.3).
        var s = new StringBuilder();
        s.AppendLine("// " + Marker + " | backup em OnGUIBridgeV274/ScriptBackups");
        s.AppendLine("internal static class " + className);
        s.AppendLine("{");
        s.AppendLine("    private static UnityEngine.GameObject target;");
        s.AppendLine("    private static void Send(string id, string text)");
        s.AppendLine("    {");
        s.AppendLine("        if (!UnityEngine.Application.isPlaying) return;");
        s.AppendLine("        if (!target) target = UnityEngine.GameObject.Find(\"SR_OnGUI_CanvasBridge_V273\");");
        s.AppendLine("        if (target) target.SendMessage(\"ReceivePacket\", new object[] { id, \"visual\", text ?? string.Empty, null }, UnityEngine.SendMessageOptions.DontRequireReceiver);");
        s.AppendLine("    }");
        foreach (string method in new[] { "Box", "Label" })
        {
            s.AppendLine("    public static void " + method + "(string id, UnityEngine.Rect rect, string text) { Send(id, text); }");
            s.AppendLine("    public static void " + method + "(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id, text); }");
            s.AppendLine("    public static void " + method + "(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id, content == null ? null : content.text); }");
            s.AppendLine("    public static void " + method + "(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id, content == null ? null : content.text); }");
            s.AppendLine("    public static void " + method + "(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id, string.Empty); }");
            s.AppendLine("    public static void " + method + "(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id, string.Empty); }");
        }
        s.AppendLine("}");
        return s.ToString();
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode."; return; }
        if (!Directory.Exists(Backups)) { report = "Nenhum backup V27.4 encontrado."; return; }
        int restored = 0, conflicts = 0;
        var sb = new StringBuilder("REVERSAO V27.4\n");
        var manifests = Directory.GetFiles(Backups, "*.path.txt").OrderByDescending(x => x).ToArray();
        HashSet<string> seen = new HashSet<string>();
        foreach (string metadata in manifests)
        {
            string[] info = File.ReadAllLines(metadata);
            if (info.Length < 2 || seen.Contains(info[0])) continue;
            string file = info[0];
            string backup = metadata.Substring(0, metadata.Length - ".path.txt".Length);
            if (!File.Exists(file) || !File.Exists(backup)) continue;
            seen.Add(file);
            if (Hash(File.ReadAllText(file)) != info[1] || !File.ReadAllText(file).Contains(Marker))
            { conflicts++; sb.AppendLine("Nao restaurado (alteracoes posteriores): " + file); continue; }
            File.Copy(backup, file, true);
            restored++;
            sb.AppendLine("Restaurado: " + file);
        }
        sb.AppendLine("Scripts restaurados: " + restored + " | conflitos: " + conflicts);
        sb.AppendLine("A cena possui um backup em SceneBackups. O Canvas V27.3 pode ser removido manualmente se nao for mais necessario.");
        AssetDatabase.Refresh();
        report = sb.ToString();
    }

    private static string Hash(string value)
    {
        using (SHA256 alg = SHA256.Create())
            return BitConverter.ToString(alg.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
    }

    private static GameObject FindInScene(string exact)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == exact) return item.gameObject;
        return null;
    }

    private static int ClosingBrace(string cleaned, int index)
    {
        int depth = 0;
        for (int i = index; i < cleaned.Length; i++)
        {
            if (cleaned[i] == '{') depth++;
            if (cleaned[i] == '}' && --depth == 0) return i;
        }
        return -1;
    }

    private static string MaskNonCode(string source)
    {
        char[] chars = source.ToCharArray();
        int state = 0; // 0 code, 1 line comment, 2 block comment, 3 string, 4 verbatim, 5 char
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            char n = i + 1 < source.Length ? source[i + 1] : '\0';
            if (state == 0)
            {
                if (c == '/' && n == '/') { chars[i++] = ' '; chars[i] = ' '; state = 1; continue; }
                if (c == '/' && n == '*') { chars[i++] = ' '; chars[i] = ' '; state = 2; continue; }
                if (c == '@' && n == '"') { chars[i++] = ' '; chars[i] = ' '; state = 4; continue; }
                if (c == '"') { chars[i] = ' '; state = 3; continue; }
                if (c == '\'') { chars[i] = ' '; state = 5; continue; }
            }
            else
            {
                if (c != '\r' && c != '\n') chars[i] = ' ';
                if (state == 1 && c == '\n') state = 0;
                if (state == 2 && c == '*' && n == '/') { chars[++i] = ' '; state = 0; }
                else if (state == 3 && c == '\\' && i + 1 < source.Length) chars[++i] = ' ';
                else if (state == 3 && c == '"') state = 0;
                else if (state == 4 && c == '"')
                {
                    if (n == '"') chars[++i] = ' ';
                    else state = 0;
                }
                else if (state == 5 && c == '\\' && i + 1 < source.Length) chars[++i] = ' ';
                else if (state == 5 && c == '\'') state = 0;
            }
        }
        return new string(chars);
    }
}
#endif
