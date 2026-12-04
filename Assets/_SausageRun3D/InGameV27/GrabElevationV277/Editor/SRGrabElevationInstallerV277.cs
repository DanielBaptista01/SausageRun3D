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
using SausageRun3D.GrabSideV276;
using SausageRun3D.GrabElevationV277;
using SausageRun3D.InGameV27;

public sealed class SRGrabElevationInstallerV277 : EditorWindow
{
    private Transform player;
    private Transform explicitMovable;
    private MonoScript grabInputScript;
    private bool approveSourceChange;
    private Vector2 scroll;
    private string report = "V27.7: Primeiro diagnostique. A regra e altura dos PES >= Y do topo do movel; nao depende do objeto de apoio.";
    private const string BackupDir = "Assets/_SausageRun3D/InGameV27/GrabElevationV277/Backups";
    private const string Guard = "SausageRun3D.GrabSideV275.SRGrabSideOnlyV275.CanStartGrabCurrentScooby()";
    private const string Marker = "/* SR_GRAB_HEIGHT_V277 */";

    private static readonly Regex InputG = new Regex(
        @"(?<![\w.])(?:UnityEngine\s*\.\s*)?Input\s*\.\s*GetKeyDown\s*\(\s*(?:UnityEngine\s*\.\s*)?KeyCode\s*\.\s*G\s*\)|" +
        @"(?<![\w.])(?:UnityEngine\s*\.\s*InputSystem\s*\.\s*)?Keyboard\s*\.\s*current\s*\.\s*gKey\s*\.\s*wasPressedThisFrame|" +
        @"(?<![\w.])(?:SausageRun3D\s*\.\s*InGameV25\s*\.\s*)?SRInputCompatV253\s*\.\s*WasPressedThisFrame\s*\(\s*(?:UnityEngine\s*\.\s*)?KeyCode\s*\.\s*G\s*\)",
        RegexOptions.Compiled);

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27.7 - Bloquear arrasto acima do topo Y")]
    private static void OpenWindow() { GetWindow<SRGrabElevationInstallerV277>("Grab Y V27.7"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | GRAB ALTURA V27.7", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Nao permite agarrar moveis quando os pes do Scooby estao na altura ou acima do topo Y do movel, MESMO em cima de outro objeto. Remove prompts distantes e protege deslocamento do movel. Preserva os comandos de outros objetos.", MessageType.Info);
        player = (Transform)EditorGUILayout.ObjectField("Scooby (raiz)", player, typeof(Transform), true);
        explicitMovable = (Transform)EditorGUILayout.ObjectField("Movel extra (opcional)", explicitMovable, typeof(Transform), true);
        if (GUILayout.Button("1 - DIAGNOSTICAR MOVEIS E PROMPTS", GUILayout.Height(32))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR REGRA DE ALTURA", GUILayout.Height(32))) Install();
        if (GUILayout.Button("3 - VALIDAR ALTURA EM PLAY", GUILayout.Height(32))) ValidatePlay();
        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("INTEGRACAO OPCIONAL AO HANDLER REAL DE G", EditorStyles.boldLabel);
        grabInputScript = (MonoScript)EditorGUILayout.ObjectField("Script que executa agarrar", grabInputScript, typeof(MonoScript), false);
        approveSourceChange = EditorGUILayout.ToggleLeft("Confirmo: proteger chamada G EXCLUSIVA do script de agarrar (com backup)", approveSourceChange);
        EditorGUILayout.HelpBox("A barreira bloqueia o MOVIMENTO, mas nao consegue cancelar automaticamente o estado interno 'segurando' de um script externo. Para isso, a etapa 4 insere uma verificacao no handler de G, somente se ele tiver uma unica chamada reconhecida e compilar no mesmo assembly.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!approveSourceChange || !grabInputScript))
            if (GUILayout.Button("4 - BACKUP + BLOQUEAR INICIO REAL DE AGARRAR", GUILayout.Height(32))) PatchGrabScript();
        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<T> Components<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (T component in root.GetComponentsInChildren<T>(true))
                if (component) yield return component;
    }

    private bool FindScene(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        { report = "Abra a cena JOGAVEL antes de usar a ferramenta."; return false; }
        if (!player)
            player = Components<Transform>(scene).FirstOrDefault(t => t.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase));
        if (!player) { report = "Nao foi possivel localizar a raiz Scooby. Selecione-a no campo acima."; return false; }
        return true;
    }

    private static Transform RootForPrompt(Transform prompt)
    {
        if (!prompt) return null;
        SRDraggableSurfaceV275 marker = prompt.GetComponentInParent<SRDraggableSurfaceV275>();
        if (marker) return marker.transform;
        for (Transform t = prompt; t; t = t.parent)
            foreach (MonoBehaviour c in t.GetComponents<MonoBehaviour>())
                if (c && c.GetType().Name == "ObjetoMordivel") return t;
        Rigidbody rb = prompt.GetComponentInParent<Rigidbody>();
        return rb ? rb.transform : prompt;
    }

    private static bool IsGrabText(string label)
    {
        string s = (label ?? "").ToLowerInvariant();
        return s.Contains("agarrar") || s.Contains("arrastar") || s.Contains("puxar móvel") || s.Contains("puxar movel");
    }

    private bool SafeTarget(Transform t)
    {
        if (!t || t == player || t.IsChildOf(player) || player.IsChildOf(t)) return false;
        Collider[] colliders = t.GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0 || colliders.Length > 80) return false;
        Bounds box = new Bounds();
        bool valid = false;
        foreach (Collider c in colliders)
        {
            if (!c || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
            if (!valid) { box = c.bounds; valid = true; } else box.Encapsulate(c.bounds);
        }
        return valid && box.size.x <= 7f && box.size.y <= 6f && box.size.z <= 7f;
    }

    private HashSet<Transform> Targets(Scene scene)
    {
        var targets = new HashSet<Transform>();
        foreach (SRDraggableSurfaceV275 marker in Components<SRDraggableSurfaceV275>(scene))
            if (SafeTarget(marker.transform)) targets.Add(marker.transform);
        foreach (SRGrabTopBarrierV276 barrier in Components<SRGrabTopBarrierV276>(scene))
            if (SafeTarget(barrier.transform)) targets.Add(barrier.transform);
        foreach (MonoBehaviour c in Components<MonoBehaviour>(scene))
            if (c.GetType().Name == "ObjetoMordivel" && SafeTarget(c.transform)) targets.Add(c.transform);
        foreach (SRHUDPromptSourceV27 prompt in Components<SRHUDPromptSourceV27>(scene))
        {
            if (!IsGrabText(prompt.actionLabel)) continue;
            Transform candidate = RootForPrompt(prompt.transform);
            if (SafeTarget(candidate)) targets.Add(candidate);
        }
        if (explicitMovable)
        {
            Transform chosen = RootForPrompt(explicitMovable);
            if (SafeTarget(chosen)) targets.Add(chosen);
        }
        return targets;
    }

    private static string PathOf(Transform t)
    {
        if (!t) return "nenhum";
        string p = t.name;
        for (Transform parent = t.parent; parent; parent = parent.parent) p = parent.name + "/" + p;
        return p;
    }

    private void Diagnose()
    {
        if (!FindScene(out Scene scene)) return;
        var targets = Targets(scene);
        int protectedCount = targets.Count(t => t.GetComponent<SRGrabTopBarrierV276>());
        int promptCount = Components<SRHUDPromptSourceV27>(scene).Count(p => IsGrabText(p.actionLabel));
        var builder = new StringBuilder();
        builder.AppendLine("DIAGNOSTICO V27.7 | CENA SEM ALTERACOES");
        builder.AppendLine("Cena: " + scene.name);
        builder.AppendLine("Scooby: " + PathOf(player));
        builder.AppendLine("Moveis: " + targets.Count + " | com trava: " + protectedCount);
        builder.AppendLine("Fontes de prompt de arrasto: " + promptCount);
        foreach (Transform item in targets)
            builder.AppendLine("- " + PathOf(item) + " | " + (item.GetComponent<SRGrabTopBarrierV276>() ? "trava ja existe" : "trava pendente"));
        builder.AppendLine("\nIMPORTANTE: a regra compara Y dos PES do Scooby com Y MAX do collider do movel, ainda que Scooby esteja apoiado em OUTRO objeto.");
        builder.AppendLine("Se nao houver marcador no objeto correto, use 'Movel extra'. Nao marque a sala inteira.");
        report = builder.ToString();
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(BackupDir);
        string path = BackupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                      "_ANTES_V277_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
        File.Copy(scene.path, path, false);
        return path;
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de instalar."; return; }
        if (!FindScene(out Scene scene)) return;
        if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Salve a cena jogavel primeiro."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        HashSet<Transform> targets = Targets(scene);
        if (targets.Count == 0) { report = "Nenhum movel elegivel: diagnostique a cena e selecione manualmente um movel."; return; }
        string backup;
        try { backup = Backup(scene); }
        catch (Exception e) { report = "Falha no backup, instalacao cancelada: " + e.Message; return; }
        int added = 0, updated = 0, linkedPrompts = 0;
        foreach (Transform target in targets)
        {
            SRDraggableSurfaceV275 marker = target.GetComponent<SRDraggableSurfaceV275>();
            if (!marker) marker = Undo.AddComponent<SRDraggableSurfaceV275>(target.gameObject);
            marker.RefreshColliders();
            SRGrabTopBarrierV276 barrier = target.GetComponent<SRGrabTopBarrierV276>();
            if (!barrier) { barrier = Undo.AddComponent<SRGrabTopBarrierV276>(target.gameObject); added++; }
            else { Undo.RecordObject(barrier, "Atualizar regra de altura V27.7"); updated++; }
            barrier.surface = marker;
            barrier.scooby = player;
            barrier.preventMovementWhileSupported = true;
            barrier.elevatedGrabGuardHorizontalRange = SRGrabElevationV277.GuardHorizontalDistance;
            SRGrabTopBarrierLateV276 late = target.GetComponent<SRGrabTopBarrierLateV276>();
            if (!late) late = Undo.AddComponent<SRGrabTopBarrierLateV276>(target.gameObject);
            else Undo.RecordObject(late, "Atualizar late barrier V27.7");
            late.barrier = barrier;
            EditorUtility.SetDirty(marker); EditorUtility.SetDirty(barrier); EditorUtility.SetDirty(late);
        }
        foreach (SRHUDPromptSourceV27 prompt in Components<SRHUDPromptSourceV27>(scene))
        {
            if (!IsGrabText(prompt.actionLabel)) continue;
            Transform source = RootForPrompt(prompt.transform);
            SRDraggableSurfaceV275 marker = source ? source.GetComponent<SRDraggableSurfaceV275>() : null;
            if (!marker)
            {
                // Link por proximidade APENAS no momento da instalacao,
                // nao modifica outros prompts (biscoitos, bau, agua etc).
                Vector3 origin = prompt.interactionCenter ? prompt.interactionCenter.position : prompt.transform.position;
                float distance = 1.15f;
                foreach (Transform target in targets)
                {
                    var surface = target.GetComponent<SRDraggableSurfaceV275>();
                    if (!surface || !SRGrabElevationV277.TryGetFurnitureBounds(surface, out Bounds b)) continue;
                    float d = Vector3.Distance(origin, b.ClosestPoint(origin));
                    if (d < distance) { distance = d; marker = surface; }
                }
            }
            Undo.RecordObject(prompt, "Configurar aviso de agarrar V27.7");
            prompt.grabTarget = marker;
            prompt.blockGrabWhenStandingOnMovable = true;
            linkedPrompts += marker ? 1 : 0;
            EditorUtility.SetDirty(prompt);
        }
        SRGrabSideOnlyV275 playerGuard = player.GetComponent<SRGrabSideOnlyV275>();
        if (!playerGuard) playerGuard = Undo.AddComponent<SRGrabSideOnlyV275>(player.gameObject);
        else Undo.RecordObject(playerGuard, "Atualizar guard do Scooby");
        playerGuard.scooby = player;
        EditorUtility.SetDirty(playerGuard);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V27.7 INSTALADA (CENA)\nBackup: " + backup +
                 "\nMoveis protegidos novos: " + added +
                 "\nMoveis atualizados: " + updated +
                 "\nPrompts associados aos moveis: " + linkedPrompts +
                 "\n\nTESTE: Scooby sobre outro objeto com pes acima do topo do movel = NAO pode deslocar/NAO deve ver G. Ao nivel do chao ao lado: G permitido.";
    }

    private void ValidatePlay()
    {
        if (!EditorApplication.isPlaying) { report = "Entre em Play para validar valores fisicos atuais."; return; }
        if (!FindScene(out Scene scene)) return;
        if (!SRGrabElevationV277.TryGetPlayerFeet(player, out Vector3 feet))
        { report = "Nao foi possivel determinar a altura dos pes."; return; }
        var builder = new StringBuilder();
        builder.AppendLine("VALIDACAO EM PLAY V27.7");
        builder.AppendLine("Y dos pes Scooby: " + feet.y.ToString("F3") + "m");
        int count = 0;
        foreach (SRGrabTopBarrierV276 b in Components<SRGrabTopBarrierV276>(scene))
        {
            if (!b || !b.surface) continue;
            count++;
            float top = SRGrabTopGeometryV276.GetHighestColliderTop(b.surface);
            float horizontal = SRGrabElevationV277.HorizontalDistanceFromFurniture(player, b.surface);
            float distance3d = SRGrabElevationV277.RealDistanceToFurniture(player, b.surface);
            bool elevated = SRGrabElevationV277.IsAboveFurnitureTop(player, b.surface);
            builder.AppendLine("- " + b.name + " | topoY=" + top.ToString("F3") +
                " | XZ=" + horizontal.ToString("F2") + " | 3D=" + distance3d.ToString("F2") +
                " | acima=" + (elevated ? "SIM" : "nao") +
                " | trava=" + (b.IsPhysicallyLocked ? "ATIVA" : "inativa") +
                " | deslocamentos anulados=" + b.BlockedMovementFrames);
        }
        builder.AppendLine("Moveis monitorados: " + count);
        builder.AppendLine("\nSE acima=SIM e XZ ate 2.70m: trava=ATIVA e o prompt Agarrar deve SUMIR. " +
                           "Se a acao G continuar gerando estado interno de arrasto, integre tambem o script original na etapa 4.");
        report = builder.ToString();
    }

    private void PatchGrabScript()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare Play antes de alterar C#."; return; }
        if (!approveSourceChange || !grabInputScript) return;
        string path = AssetDatabase.GetAssetPath(grabInputScript);
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        { report = "Script .cs nao encontrado."; return; }
        string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        if (!name.Contains("arrast") && !name.Contains("mord") && !name.Contains("grab") && name != "objetomordivel")
        { report = "Protecao: o nome do script nao indica a mecanica de agarrar. Nao alterei nada."; return; }
        string sourceAssembly = CompilationPipeline.GetAssemblyNameFromScriptPath(path);
        string guardAssembly = CompilationPipeline.GetAssemblyNameFromScriptPath(
            "Assets/_SausageRun3D/InGameV27/GrabSideV275/Runtime/SRGrabSideOnlyV275.cs");
        if (sourceAssembly != guardAssembly)
        { report = "Assemblies diferentes: " + sourceAssembly + " vs " + guardAssembly + ". Nada alterado, para evitar CS0400."; return; }
        string source = File.ReadAllText(path);
        if (source.Contains("/* SR_GRAB_SIDE_V275 */") || source.Contains(Marker))
        { report = "Esse script ja contem guard de G da V27.5/V27.7. A alteracao de SRGrabSideOnlyV275 agora inclui a regra Y; nao duplicarei o guard."; return; }
        if (source.Contains("\"\"\"")) { report = "Contem strings C# multilinhas: requer integracao manual. Nada alterado."; return; }
        List<Match> matches = InputG.Matches(source).Cast<Match>().Where(m => IsCodeAt(source, m.Index)).ToList();
        if (matches.Count != 1)
        { report = "Encontrei " + matches.Count + " chamadas G reconhecidas no arquivo. Somente um local unico e seguro pode ser migrado. Nao alterei nada."; return; }
        Directory.CreateDirectory(BackupDir);
        string backup = BackupDir + "/" + Path.GetFileName(path) + "_ANTES_G_V277_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".txt";
        File.WriteAllText(backup, source, new UTF8Encoding(false));
        Match selected = matches[0];
        string patched = source.Substring(0, selected.Index) + "(" + selected.Value + " && " + Guard + ") " + Marker +
                         source.Substring(selected.Index + selected.Length);
        File.WriteAllText(path, patched, new UTF8Encoding(false));
        approveSourceChange = false;
        AssetDatabase.Refresh();
        report = "COMANDO DE AGARRAR PROTEGIDO\nArquivo: " + path + "\nBackup: " + backup +
                 "\nUma unica chamada G foi condicionada. Nao foram alteradas outras teclas/acoes.\n" +
                 "Valide em Play; se o script possui um segundo caminho para iniciar arrasto, ele deve ser protegido no proprio handler.";
    }

    private static bool IsCodeAt(string source, int position)
    {
        bool text = false, character = false, line = false, block = false, escape = false;
        for (int i = 0; i < position; i++)
        {
            char c = source[i], n = i + 1 < source.Length ? source[i + 1] : '\0';
            if (line) { if (c == '\n') line = false; continue; }
            if (block) { if (c == '*' && n == '/') { block = false; i++; } continue; }
            if (text || character)
            {
                if (escape) { escape = false; continue; }
                if (c == '\\') { escape = true; continue; }
                if ((text && c == '"') || (character && c == '\'')) { text = false; character = false; }
                continue;
            }
            if (c == '/' && n == '/') { line = true; i++; }
            else if (c == '/' && n == '*') { block = true; i++; }
            else if (c == '"') text = true;
            else if (c == '\'') character = true;
        }
        return !text && !character && !line && !block;
    }
}
#endif
