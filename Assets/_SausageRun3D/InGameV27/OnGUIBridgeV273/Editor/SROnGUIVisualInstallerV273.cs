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
/// Migra somente chamadas de desenho GUI.Box/GUI.Label dentro de OnGUI de runtime
/// para um relé local por arquivo + Canvas visual. Não edita métodos de OnGUI
/// com botões, entrada, GUILayout ou outros métodos IMGUI.
/// Nunca acrescenta dependencias de assembly aos scripts antigos.
/// </summary>
public sealed class SROnGUIVisualInstallerV273 : EditorWindow
{
    private const string RootName = "SR_OnGUI_CanvasBridge_V273";
    private const string BackupFolder = "Assets/_SausageRun3D/InGameV27/OnGUIBridgeV273/ScriptBackups";
    private const string SceneBackupFolder = "Assets/_SausageRun3D/InGameV27/OnGUIBridgeV273/SceneBackups";
    private const string Marker = "SR_V273_RELAY";
    private static readonly Regex OnGuiRegex = new Regex(@"\bvoid\s+OnGUI\s*\(\s*\)\s*\{", RegexOptions.Compiled);
    private static readonly Regex BoxLabelRegex = new Regex(@"\bGUI\s*\.\s*(Box|Label)\s*\(", RegexOptions.Compiled);
    private static readonly Regex UnsupportedRegex = new Regex(@"\b(?:GUILayout|EditorGUILayout|Event\s*\.\s*current|Input\s*\.|GUI\s*\.\s*(?:Button|Toggle|TextField|PasswordField|TextArea|SelectionGrid|Toolbar|HorizontalSlider|VerticalSlider|Window|ModalWindow|DragWindow|BeginGroup|BeginScrollView|EndScrollView|DrawTexture|DrawTextureWithTexCoords|SetNextControlName|FocusControl))", RegexOptions.Compiled);
    private readonly List<Candidate> candidates = new List<Candidate>();
    private string report = "1 - Diagnosticar identifica OnGUI visuais. Nao modifica o projeto.";
    private Vector2 scroll;
    private bool confirmed;

    private sealed class Candidate
    {
        public string path;
        public string source;
        public string reason;
        public string proxyName;
        public int callCount;
        public bool eligible;
    }

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27.3 - Converter paineis OnGUI para Canvas")]
    private static void Open()
    {
        GetWindow<SROnGUIVisualInstallerV273>("OnGUI > Canvas V27.3");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | SOMENTE LAYOUT DOS OnGUI", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Preserva os coracoes e o objetivo V27. Converte caixas e textos OnGUI para cartoes UGUI com estilo do jogo. OnGUI que controla botoes, entradas ou GUILayout nao sera alterado sem codigo especifico.", MessageType.Info);
        if (GUILayout.Button("1 - DIAGNOSTICAR OnGUI VISUAIS", GUILayout.Height(34))) Diagnose();
        confirmed = EditorGUILayout.ToggleLeft("Confirmo: gerar backup e converter SOMENTE desenho", confirmed);
        using (new EditorGUI.DisabledScope(!confirmed || candidates.Count == 0))
            if (GUILayout.Button("2 - BACKUP + INSTALAR PAINEIS CANVAS V27.3", GUILayout.Height(34))) Install();
        if (GUILayout.Button("3 - VALIDAR INSTALACAO", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("4 - REVERTER SCRIPTS V27.3 E CANVAS", GUILayout.Height(34))) Revert();
        EditorGUILayout.Space(8);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static bool IsRuntimeSource(string path)
    {
        string p = path.Replace('\\', '/');
        return p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
               p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
               !p.Contains("/Editor/") && !p.Contains("/EditorTools/") &&
               !p.Contains("/OnGUIBridgeV273/") && !p.Contains("/ScriptBackups/");
    }

    private void Diagnose()
    {
        candidates.Clear();
        confirmed = false;
        var sb = new StringBuilder();
        int convertible = 0, guarded = 0, manual = 0;
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!IsRuntimeSource(path)) continue;
            string source;
            try { source = File.ReadAllText(path); }
            catch { continue; }
            if (!OnGuiRegex.IsMatch(source)) continue;
            Candidate c = Inspect(path, source);
            if (c == null) continue;
            candidates.Add(c);
            if (c.eligible) convertible++;
            else if (c.reason.StartsWith("JA CONVERTIDO")) guarded++;
            else manual++;
        }
        sb.AppendLine("DIAGNOSTICO OnGUI VISUAL V27.3 (SEM ALTERAR CENA)");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Arquivos com OnGUI: " + candidates.Count);
        sb.AppendLine("Conversoes visuais seguras: " + convertible);
        sb.AppendLine("Ja convertidos V27.3: " + guarded);
        sb.AppendLine("Para revisao manual: " + manual);
        sb.AppendLine("---");
        foreach (Candidate c in candidates)
            sb.AppendLine(c.path + "\n    " + c.reason + " (chamadas: " + c.callCount + ")");
        sb.AppendLine("---");
        sb.AppendLine("O migrador nao substitui GUI.Button/GUILayout nem altera scripts de camera, IA ou gameplay.");
        sb.AppendLine("Roteamento sem dependencia global::SausageRun3D: classes proxy sao locais ao arquivo alterado.");
        report = sb.ToString();
        Repaint();
    }

    private static Candidate Inspect(string path, string source)
    {
        Candidate result = new Candidate { path = path, source = source, proxyName = "SRV273Proxy_" + ShortHash(path) };
        if (source.Contains(Marker))
        {
            result.reason = "JA CONVERTIDO V27.3";
            return result;
        }
        string sanitized = MaskNonCode(source);
        int methodCount = 0, drawCount = 0;
        foreach (Match method in OnGuiRegex.Matches(sanitized))
        {
            int opening = method.Index + method.Length - 1;
            int close = MatchBrace(sanitized, opening);
            if (close <= opening) { result.reason = "OnGUI: bloco nao balanceado"; return result; }
            string body = sanitized.Substring(opening + 1, close - opening - 1);
            methodCount++;
            if (UnsupportedRegex.IsMatch(body))
            {
                result.reason = "REVISAR: contem GUI interativo / GUILayout / entrada";
                return result;
            }
            MatchCollection allCalls = Regex.Matches(body, @"\bGUI\s*\.\s*([A-Za-z]+)\s*\(");
            foreach (Match call in allCalls)
            {
                string name = call.Groups[1].Value;
                if (name != "Box" && name != "Label")
                {
                    result.reason = "REVISAR: chamada GUI." + name;
                    return result;
                }
            }
            drawCount += BoxLabelRegex.Matches(body).Count;
        }
        result.callCount = drawCount;
        result.eligible = methodCount > 0 && drawCount > 0;
        result.reason = result.eligible ? "SEGURO: Box/Label sem botoes ou entrada" : "REVISAR: nenhum Box/Label seguro";
        return result;
    }

    private static string ShortHash(string text)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            return BitConverter.ToString(hash, 0, 7).Replace("-", "");
        }
    }

    private static string MaskNonCode(string source)
    {
        // Mascaramento sem mudar indices: ignora literais e comentarios ao procurar
        // os tokens GUI.Box/GUI.Label e as chaves dos metodos.
        var chars = source.ToCharArray();
        int state = 0; // 0 codigo, 1 comentario linha, 2 bloco, 3 string, 4 verbatim, 5 char
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i], n = i + 1 < source.Length ? source[i + 1] : '\0';
            if (state == 0)
            {
                if (c == '/' && n == '/') { chars[i++] = ' '; chars[i] = ' '; state = 1; continue; }
                if (c == '/' && n == '*') { chars[i++] = ' '; chars[i] = ' '; state = 2; continue; }
                if (c == '@' && n == '"') { chars[i++] = ' '; chars[i] = ' '; state = 4; continue; }
                if (c == '"') { chars[i] = ' '; state = (i > 0 && source[i-1] == '@') ? 4 : 3; continue; }
                if (c == '\'') { chars[i] = ' '; state = 5; continue; }
            }
            else
            {
                if (c != '\n' && c != '\r') chars[i] = ' ';
                if (state == 1 && c == '\n') state = 0;
                if (state == 2 && c == '*' && n == '/') { chars[++i] = ' '; state = 0; }
                else if (state == 3 && c == '\\') { if (i + 1 < source.Length) chars[++i] = ' '; }
                else if (state == 3 && c == '"') state = 0;
                else if (state == 4 && c == '"')
                {
                    if (n == '"') chars[++i] = ' ';
                    else state = 0;
                }
                else if (state == 5 && c == '\\') { if (i+1 < source.Length) chars[++i] = ' '; }
                else if (state == 5 && c == '\'') state = 0;
            }
        }
        return new string(chars);
    }

    private static int MatchBrace(string sanitized, int opening)
    {
        int depth = 0;
        for (int i = opening; i < sanitized.Length; i++)
        {
            if (sanitized[i] == '{') depth++;
            if (sanitized[i] == '}' && --depth == 0) return i;
        }
        return -1;
    }

    private static string TransformSource(Candidate candidate)
    {
        string source = candidate.source;
        // Remove somente o guarda gerado pelo migrador antigo, que impedia
        // a atualizacao do texto dinamico quando a V27 estava instalada.
        source = Regex.Replace(source,
            @"^[ \t]*if\s*\(UnityEngine\.Application\.isPlaying\s*&&\s*UnityEngine\.GameObject\.Find\(\""SR_InGameHUD_V27\""\)\s*!=\s*null\)\s*return;\s*//\s*SR_V27_ONGUI_GUARD\s*\r?\n?",
            "", RegexOptions.Multiline);

        string sanitized = MaskNonCode(source);
        var edits = new List<Tuple<int, int, string>>();
        int count = 0;
        foreach (Match method in OnGuiRegex.Matches(sanitized))
        {
            int opening = method.Index + method.Length - 1;
            int close = MatchBrace(sanitized, opening);
            if (close < opening) continue;
            string body = sanitized.Substring(opening + 1, close - opening - 1);
            foreach (Match draw in BoxLabelRegex.Matches(body))
            {
                int absolute = opening + 1 + draw.Index;
                int line = 1;
                for (int i = 0; i < absolute; i++) if (source[i] == '\n') line++;
                string id = candidate.proxyName + "_" + line + "_" + count++;
                string kind = draw.Groups[1].Value;
                string replacement = candidate.proxyName + "." + kind + "(\"" + id + "\", ";
                edits.Add(Tuple.Create(absolute, draw.Length, replacement));
            }
        }
        edits.Sort((a,b) => b.Item1.CompareTo(a.Item1));
        StringBuilder patched = new StringBuilder(source);
        foreach (var edit in edits)
        {
            patched.Remove(edit.Item1, edit.Item2);
            patched.Insert(edit.Item1, edit.Item3);
        }
        patched.AppendLine();
        patched.AppendLine(GenerateLocalRelay(candidate.proxyName));
        return patched.ToString();
    }

    private static string GenerateLocalRelay(string cls)
    {
        // O relay vive no MESMO assembly do script alterado. Assim, scripts antigos
        // com .asmdef nao precisam referenciar a HUD (evita CS0400 / referencias).
        string template = @"
// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class __CLASS__
{
    private static UnityEngine.GameObject target;
    private static void Send(string id, string kind, string text)
    {
        if (!UnityEngine.Application.isPlaying) return;
        if (!target) target = UnityEngine.GameObject.Find(""SR_OnGUI_CanvasBridge_V273"");
        if (target) target.SendMessage(""ReceivePacket"", new object[] { id, kind, text ?? """", null }, UnityEngine.SendMessageOptions.DontRequireReceiver);
    }
    public static void Box(string id, UnityEngine.Rect rect, string text) { Send(id,""box"",text); }
    public static void Box(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,""box"",text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,""box"",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,""box"",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,""box"",""""); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,""box"",""""); }
    public static void Label(string id, UnityEngine.Rect rect, string text) { Send(id,""label"",text); }
    public static void Label(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,""label"",text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,""label"",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,""label"",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,""label"",""""); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,""label"",""""); }
}
";
        return template.Replace("__CLASS__", cls);
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de instalar."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        { report = "Abra uma cena jogavel SALVA."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(BackupFolder);
        Directory.CreateDirectory(SceneBackupFolder);
        string sceneCopy = Path.Combine(SceneBackupFolder,
            scene.name + "_ANTES_V273_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity");
        try { File.Copy(scene.path, sceneCopy); }
        catch (Exception e) { report = "Backup da cena falhou: " + e.Message; return; }

        GameObject root = FindRoot(scene);
        if (!root)
        {
            root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Instalar UI OnGUI V27.3");
        }
        if (!root.GetComponent<SRCanvasGuiBridgeV273>())
            Undo.AddComponent<SRCanvasGuiBridgeV273>(root);
        if (!root.activeSelf) { Undo.RecordObject(root,"Ativar UI V27.3"); root.SetActive(true); }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        int files = 0, calls = 0;
        StringBuilder sb = new StringBuilder("INSTALACAO V27.3\nCena: " + scene.name + "\nBackup cena: " + sceneCopy + "\n");
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        foreach (Candidate c in candidates.Where(x => x.eligible))
        {
            string current;
            try { current = File.ReadAllText(c.path); }
            catch (Exception e) { sb.AppendLine("Sem acesso: " + c.path + " : " + e.Message); continue; }
            if (!string.Equals(current, c.source, StringComparison.Ordinal))
            { sb.AppendLine("IGNORADO: mudou apos diagnostico: " + c.path); continue; }
            string backupName = ShortHash(c.path) + "_" + timestamp + ".txt";
            string backupPath = Path.Combine(BackupFolder, backupName);
            try
            {
                string patched = TransformSource(c);
                if (patched == current) continue;
                File.WriteAllText(backupPath, current, new UTF8Encoding(false));
                File.WriteAllText(backupPath + ".path.txt", c.path + "\n" + ShortHash(patched), new UTF8Encoding(false));
                File.WriteAllText(c.path, patched, new UTF8Encoding(false));
                files++; calls += c.callCount;
                sb.AppendLine("CONVERTIDO: " + c.path + " (" + c.callCount + " chamadas)\nBackup: " + backupPath);
            }
            catch (Exception e) { sb.AppendLine("FALHA " + c.path + " : " + e.Message); }
        }
        sb.AppendLine("---\nArquivos convertidos: " + files + " | chamadas redirecionadas: " + calls);
        sb.AppendLine("OnGUI interativos foram deixados intactos.");
        sb.AppendLine("Os textos dinamicos passam pelo relay para Canvas (as caixas IMGUI ficam vazias/ocultas).\nReinicie Play para verificar.");
        report = sb.ToString();
        confirmed = false;
        AssetDatabase.Refresh();
        Repaint();
    }

    private static GameObject FindRoot(Scene scene)
    {
        foreach (var item in scene.GetRootGameObjects())
        {
            foreach (var t in item.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.name == RootName) return t.gameObject;
        }
        return null;
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode."; return; }
        var sb = new StringBuilder("REVERSAO V27.3\n");
        int restored = 0, skipped = 0;
        if (Directory.Exists(BackupFolder))
        {
            string[] manifests = Directory.GetFiles(BackupFolder, "*.txt.path.txt");
            Array.Sort(manifests);
            Array.Reverse(manifests);
            var pathsRestored = new HashSet<string>();
            foreach (string meta in manifests)
            {
                string[] info = File.ReadAllLines(meta);
                if (info.Length < 2) continue;
                string path = info[0];
                string hash = info[1];
                if (pathsRestored.Contains(path)) continue;
                string backup = meta.Substring(0, meta.Length - ".path.txt".Length);
                if (!File.Exists(path) || !File.Exists(backup)) continue;
                string current = File.ReadAllText(path);
                if (!current.Contains(Marker) || ShortHash(current) != hash)
                {
                    skipped++;
                    sb.AppendLine("NAO RESTAURADO (arquivo editado depois): " + path);
                    continue;
                }
                File.Copy(backup, path, true);
                restored++;
                pathsRestored.Add(path);
                sb.AppendLine("RESTAURADO: " + path);
            }
        }
        Scene scene = SceneManager.GetActiveScene();
        GameObject root = FindRoot(scene);
        if (root)
        {
            Undo.DestroyObjectImmediate(root);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        sb.AppendLine("Scripts restaurados: " + restored + " | pulados por seguranca: " + skipped);
        report = sb.ToString();
        AssetDatabase.Refresh();
    }
}
#endif
