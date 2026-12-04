#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.GrabSideV275;

public sealed class SRGrabSideOnlyInstallerV275 : EditorWindow
{
    private Transform scooby;
    private MonoScript grabInputScript;
    private bool approveSourceChange;
    private Vector2 scroll;
    private string report = "Abra a cena JOGAVEL fora do Play Mode. Execute o diagnostico primeiro.";
    private const string SceneBackupDir = "Assets/_SausageRun3D/InGameV27/GrabSideV275/SceneBackups";
    private const string SourceBackupDir = "Assets/_SausageRun3D/InGameV27/GrabSideV275/ScriptBackups";
    private const string Hook = "SausageRun3D.GrabSideV275.SRGrabSideOnlyV275.CanStartGrabCurrentScooby()";
    private const string Marker = "/* SR_GRAB_SIDE_V275 */";

    private static readonly Regex InputG = new Regex(
        @"(?<![\w.])(?:UnityEngine\s*\.\s*)?Input\s*\.\s*GetKeyDown\s*\(\s*(?:UnityEngine\s*\.\s*)?KeyCode\s*\.\s*G\s*\)|" +
        @"(?<![\w.])(?:UnityEngine\s*\.\s*InputSystem\s*\.\s*)?Keyboard\s*\.\s*current\s*\.\s*gKey\s*\.\s*wasPressedThisFrame|" +
        @"(?<![\w.])(?:SausageRun3D\s*\.\s*InGameV25\s*\.\s*)?SRInputCompatV253\s*\.\s*WasPressedThisFrame\s*\(\s*(?:UnityEngine\s*\.\s*)?KeyCode\s*\.\s*G\s*\)",
        RegexOptions.Compiled);

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27.5 - Bloquear agarrar em cima dos moveis")]
    public static void ShowWindow()
    {
        GetWindow<SRGrabSideOnlyInstallerV275>("Agarrar V27.5");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | AGARRAR SOMENTE PELA LATERAL V27.5", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Impede agarrar/arrastar quando Scooby esta apoiado EM CIMA de um movel. Protege o prompt E oferece integracao segura ao comando G real. Nao muda colisores, fisica, cameras, IA ou animacoes.", MessageType.Info);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby (raiz)", scooby, typeof(Transform), true);
        EditorGUILayout.Space(7);
        if (GUILayout.Button("1 - DIAGNOSTICAR OBJETOS E COMANDO G", GUILayout.Height(32))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR BLOQUEIO NOS OBJETOS", GUILayout.Height(32))) InstallScene();
        if (GUILayout.Button("VALIDAR ESTADO EM PLAY (SCOOBY SOBRE MOVEL?)", GUILayout.Height(30))) ValidatePlay();
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("PROTEGER O COMANDO G ORIGINAL", EditorStyles.boldLabel);
        grabInputScript = (MonoScript)EditorGUILayout.ObjectField("Script que executa agarrar", grabInputScript, typeof(MonoScript), false);
        approveSourceChange = EditorGUILayout.ToggleLeft("Confirmo alterar APENAS uma chamada de G neste script, apos backup", approveSourceChange);
        EditorGUILayout.HelpBox("O bloqueio REAL depende de integrar o teste ao handler que inicia o agarrar. O botao 3 so altera o arquivo se encontrar EXATAMENTE uma chamada G reconhecida em codigo e se for Assembly-CSharp. Caso contrario, nao altera nada.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!approveSourceChange || !grabInputScript))
            if (GUILayout.Button("3 - BACKUP + PROTEGER CHAMADA G DO SCRIPT SELECIONADO", GUILayout.Height(33))) PatchSelectedController();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void Diagnose()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) { report = "Cena invalida."; return; }
        if (!scooby) scooby = FindScooby(scene);
        var prompts = GrabPrompts(scene);
        List<string> sourceLines = new List<string>();
        MonoScript best = null;
        string[] preferred = { "ScoobyMordida", "ObjetoMordivel", "SR58MordidaCurta" };
        foreach (string name in preferred)
        {
            string[] guids = AssetDatabase.FindAssets(name + " t:MonoScript");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != name || !File.Exists(path)) continue;
                string src = File.ReadAllText(path);
                int calls = CountCodeG(src);
                sourceLines.Add(name + ": " + path + " | chamadas de G: " + calls +
                    (src.Contains(Marker) ? " | JA PROTEGIDO" : ""));
                if (calls == 1 && !best) best = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            }
        }
        if (!grabInputScript && best) grabInputScript = best;
        report = "DIAGNOSTICO V27.5 (SEM MODIFICAR NADA)\n" +
                 "Cena: " + scene.name + "\n" +
                 "Scooby: " + (scooby ? FullPath(scooby) : "NAO ENCONTRADO") + "\n" +
                 "Fontes de prompt Agarrar/Arrastar: " + prompts.Count + "\n" +
                 "Marcadores ja instalados: " + SceneComponents<SRDraggableSurfaceV275>(scene).Count + "\n" +
                 "Guard no Scooby: " + (scooby && scooby.GetComponent<SRGrabSideOnlyV275>() ? "SIM" : "NAO") + "\n" +
                 "Scripts candidatos:\n - " + string.Join("\n - ", sourceLines.ToArray()) + "\n\n" +
                 "ETAPA 2: instala marcadores para detectar pes sobre a superficie e ocultar prompts invalidos.\n" +
                 "ETAPA 3: protege o handler original de G, se a chamada for reconhecida.\n" +
                 "Sem a etapa 3 (ou integracao manual equivalente) NAO e possivel assegurar que o movimento do movel esteja bloqueado: apenas o aviso fica oculto.";
        Repaint();
    }

    private void InstallScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode antes de instalar."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrWhiteSpace(scene.path)) { report = "Abra uma cena jogavel salva."; return; }
        if (!scooby) scooby = FindScooby(scene);
        if (!scooby) { report = "Nao encontrei a raiz Scooby. Selecione o Scooby no campo acima."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!BackupScene(scene, out string backup)) return;

        int marked = 0;
        SRGrabSideOnlyV275 guard = scooby.GetComponent<SRGrabSideOnlyV275>();
        if (!guard) guard = Undo.AddComponent<SRGrabSideOnlyV275>(scooby.gameObject);
        guard.scooby = scooby;
        EditorUtility.SetDirty(guard);
        var targets = new HashSet<Transform>();
        foreach (var prompt in GrabPrompts(scene))
        {
            Transform t = BestMovableRoot(prompt.transform);
            if (t && t != scooby && !t.IsChildOf(scooby)) targets.Add(t);
        }
        // Alguns moveis so possuem ObjetoMordivel; incluem-se tambem esses,
        // desde que tenham colisores reais (e nao apenas mesh decorativo).
        foreach (var go in scene.GetRootGameObjects())
            foreach (var component in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (component && component.GetType().Name == "ObjetoMordivel" &&
                    component.GetComponentInChildren<Collider>(true))
                    targets.Add(component.transform);

        int noCollider = 0;
        foreach (Transform t in targets)
        {
            if (!t.GetComponentInChildren<Collider>(true)) { noCollider++; continue; }
            SRDraggableSurfaceV275 existing = t.GetComponent<SRDraggableSurfaceV275>();
            if (!existing) { existing = Undo.AddComponent<SRDraggableSurfaceV275>(t.gameObject); marked++; }
            existing.RefreshColliders();
            EditorUtility.SetDirty(existing);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "INSTALACAO V27.5 (CENA)\n" +
                 "Backup da cena: " + backup + "\n" +
                 "Guard instalado no Scooby: SIM\n" +
                 "Objetos com marcador novo: " + marked + "\n" +
                 "Alvos sem Collider: " + noCollider + "\n" +
                 "Objetos examinados: " + targets.Count + "\n" +
                 "OBS: O PROMPT de agarrar sera bloqueado em cima desses moveis.\n" +
                 "Para bloquear a ACAO REAL, execute a etapa 3 quando o diagnostico reconhecer a chamada G do script original, ou inclua manualmente CanStartGrab no metodo que inicia o agarrar.";
    }

    private void ValidatePlay()
    {
        if (!EditorApplication.isPlaying)
        {
            report = "Entre em Play para validar o contato real entre Scooby e o movel.";
            return;
        }
        GameObject player = GameObject.Find("Scooby");
        if (!player)
        {
            report = "Scooby nao encontrado na cena ativa em Play.";
            return;
        }
        SRGrabSideOnlyV275 guard = player.GetComponent<SRGrabSideOnlyV275>();
        if (!guard) guard = player.GetComponentInChildren<SRGrabSideOnlyV275>(true);
        if (!guard)
        {
            report = "Guard nao encontrado no Scooby. Saia do Play e execute etapa 2.";
            return;
        }
        bool supported = guard.IsOnDraggableTop;
        report = "ESTADO EM PLAY\n" +
                 "Scooby em cima de objeto arrastavel: " + (supported ? "SIM" : "NAO") + "\n" +
                 "Pode comecar a agarrar: " + (SRGrabSideOnlyV275.CanStartGrab(player.transform) ? "SIM" : "NAO") + "\n" +
                 "Superficie detectada: " + (guard.SurfaceBelow ? guard.SurfaceBelow.name : "nenhuma") + "\n\n" +
                 "Teste: aproxime-se pela lateral (deve permitir), suba no objeto (deve bloquear)," +
                 " desca e tente novamente (deve permitir).";
    }

    private void PatchSelectedController()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode antes de modificar C#."; return; }
        if (!approveSourceChange || !grabInputScript) return;
        string path = AssetDatabase.GetAssetPath(grabInputScript);
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        { report = "Arquivo C# nao encontrado."; return; }
        string name = Path.GetFileNameWithoutExtension(path);
        // Somente scripts que de fato controlam mordida/agarrar; nunca altera HUD, MariaAI,
        // Camera ou classe aleatoria com a mesma tecla G.
        if (name.IndexOf("mord", StringComparison.OrdinalIgnoreCase) < 0 &&
            name.IndexOf("arrast", StringComparison.OrdinalIgnoreCase) < 0 &&
            name.IndexOf("grab", StringComparison.OrdinalIgnoreCase) < 0 &&
            name != "ObjetoMordivel")
        { report = "Script nao e de agarrar/mordida. Recusado para proteger outras mecanicas: " + name; return; }
        string assembly = CompilationPipeline.GetAssemblyNameFromScriptPath(path);
        string guardAssembly = CompilationPipeline.GetAssemblyNameFromScriptPath(
            "Assets/_SausageRun3D/InGameV27/GrabSideV275/Runtime/SRGrabSideOnlyV275.cs");
        if (!string.Equals(assembly, guardAssembly, StringComparison.Ordinal))
        {
            report = "Falha segura: o script esta em assembly diferente do guard (" + assembly + " vs " + guardAssembly + ").\n" +
                     "Para evitar CS0400/CS0246, nao alterei nada. Integre manualmente usando referencia de assembly apropriada.";
            return;
        }
        string current = File.ReadAllText(path);
        if (current.Contains(Marker)) { report = "Ja protegido: " + path; return; }
        MatchCollection calls = InputG.Matches(current);
        var valid = calls.Cast<Match>().Where(m => IsCodeAt(current, m.Index)).ToList();
        if (valid.Count != 1)
        {
            report = "INTEGRACAO AUTOMATICA NAO APLICADA: " + path +
                     "\nChamadas G reconhecidas em codigo: " + valid.Count + " (necessaria EXATAMENTE 1).\n" +
                     "A mecanica precisa ser revisada no codigo-fonte. Nao sera alterada por tentativa.";
            return;
        }
        Directory.CreateDirectory(SourceBackupDir);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        string backup = SourceBackupDir + "/" + name + "_ANTES_V275_" + stamp + ".cs.txt";
        File.WriteAllText(backup, current, new UTF8Encoding(false));
        File.WriteAllText(backup + ".origem.txt", path, new UTF8Encoding(false));
        Match match = valid[0];
        string original = match.Value;
        string replacement = "(" + original + " && " + Hook + ") " + Marker;
        string updated = current.Substring(0, match.Index) + replacement + current.Substring(match.Index + match.Length);
        File.WriteAllText(path, updated, new UTF8Encoding(false));
        AssetDatabase.Refresh();
        approveSourceChange = false;
        report = "SCRIPT DE G PROTEGIDO\n" +
                 "Arquivo: " + path + "\n" +
                 "Backup original: " + backup + "\n" +
                 "Reescritas: 1 chamada de G. Nao modificou outras teclas nem metodos.\n" +
                 "GUARD: " + Hook + "\n\n" +
                 "IMPORTANTE: teste o arrasto lateral e em cima no PLAY, e confira o Console.\n" +
                 "Se a mecanica usar OUTRA entrada ou metodo, essa protecao pode ser parcial; revise a origem com o diagnostico.";
    }

    private static bool IsCodeAt(string source, int index)
    {
        // Exclui comentarios e strings antes do match. Sem reescrever arquivos que
        // usam raw strings C# (gramatica de delimitadores variavel).
        if (source.Contains("\"\"\"")) return false;
        bool quote = false, character = false, lineComment = false, blockComment = false, escape = false;
        for (int i = 0; i < index; i++)
        {
            char c = source[i], next = i + 1 < index ? source[i + 1] : '\0';
            if (lineComment) { if (c == '\n') lineComment = false; continue; }
            if (blockComment) { if (c == '*' && next == '/') { blockComment = false; i++; } continue; }
            if (quote || character)
            {
                if (escape) { escape = false; continue; }
                if (c == '\\') { escape = true; continue; }
                if (quote && c == '"') quote = false;
                else if (character && c == '\'') character = false;
                continue;
            }
            if (c == '/' && next == '/') { lineComment = true; i++; }
            else if (c == '/' && next == '*') { blockComment = true; i++; }
            else if (c == '"') quote = true;
            else if (c == '\'') character = true;
        }
        return !quote && !character && !lineComment && !blockComment;
    }

    private static int CountCodeG(string s)
    {
        int count = 0;
        foreach (Match m in InputG.Matches(s)) if (IsCodeAt(s, m.Index)) count++;
        return count;
    }

    private static bool BackupScene(Scene scene, out string path)
    {
        path = null;
        try
        {
            Directory.CreateDirectory(SceneBackupDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            path = SceneBackupDir + "/" + scene.name + "_ANTES_GRAB_V275_" + stamp + ".unity";
            File.Copy(scene.path, path, false);
            AssetDatabase.Refresh();
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Backup da cena falhou: " + ex);
            return false;
        }
    }

    private static Transform FindScooby(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) return root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) return t;
        }
        return null;
    }

    private static List<SausageRun3D.InGameV27.SRHUDPromptSourceV27> GrabPrompts(Scene scene)
    {
        List<SausageRun3D.InGameV27.SRHUDPromptSourceV27> found = new List<SausageRun3D.InGameV27.SRHUDPromptSourceV27>();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var prompt in root.GetComponentsInChildren<SausageRun3D.InGameV27.SRHUDPromptSourceV27>(true))
            {
                string title = (prompt.actionLabel ?? "").ToLowerInvariant();
                if (title.Contains("agarrar") || title.Contains("arrastar")) found.Add(prompt);
            }
        return found;
    }

    private static Transform BestMovableRoot(Transform prompt)
    {
        if (!prompt) return null;
        Transform current = prompt;
        // Prioriza a raiz de um ObjetoMordivel sobre os filhos decorativos.
        for (int depth = 0; current && depth < 5; depth++, current = current.parent)
        {
            foreach (MonoBehaviour script in current.GetComponents<MonoBehaviour>())
                if (script && script.GetType().Name == "ObjetoMordivel") return current;
        }
        Rigidbody rb = prompt.GetComponentInParent<Rigidbody>();
        if (rb && rb.GetComponentInChildren<Collider>(true)) return rb.transform;
        if (prompt.GetComponentInChildren<Collider>(true)) return prompt;
        if (prompt.parent && prompt.parent.GetComponentInChildren<Collider>(true) &&
            prompt.parent.GetComponentsInChildren<Collider>(true).Length < 25)
            return prompt.parent;
        return prompt;
    }

    private static List<T> SceneComponents<T>(Scene scene) where T : Component
    {
        var items = new List<T>();
        foreach (var root in scene.GetRootGameObjects())
            items.AddRange(root.GetComponentsInChildren<T>(true));
        return items;
    }

    private static string FullPath(Transform t)
    {
        string name = t.name;
        while (t.parent) { t = t.parent; name = t.name + "/" + name; }
        return name;
    }
}
#endif
